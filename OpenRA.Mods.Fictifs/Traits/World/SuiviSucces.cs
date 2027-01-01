#region Copyright & License Information
/*
 * Copyright (c) The OpenRA Developers and Contributors
 * This file is part of OpenRA, which is free software. It is made
 * available to you under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3 of
 * the License, or (at your option) any later version. For more
 * information, see COPYING.
 */
#endregion

using System;
using System.Collections.Generic;
using System.Linq;
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Traits.Render;
using OpenRA.Mods.Fictifs.Activities;
using OpenRA.Mods.Fictifs.Succes;
using OpenRA.Network;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Succès : compte ce que fait le joueur de CE PC et débloque les succès de mods/fictifs/succes.yaml.
	//
	// Ne fait qu'observer : aucun ordre, aucun tirage au hasard partagé, rien de synchronisé. Les
	// compteurs sont donc différents chez chaque joueur sans risque de désynchronisation. Toutes les
	// entrées passent par Observer, qui avale les erreurs : une exception chez un seul joueur
	// arrêterait sa partie.
	[TraitLocation(SystemActors.World)]
	[Desc("Tracks the local player's achievements (mods/fictifs/succes.yaml).")]
	public class SuiviSuccesInfo : TraitInfo
	{
		[Desc("A unit killed within this many ticks after breaking a ceasefire counts as a betrayal.")]
		public readonly int DelaiTrahison = 2250;

		public override object Create(ActorInitializer init) { return new SuiviSucces(init.Self, this); }
	}

	public enum StadeSucces { EnCours, ResteLaFin, Impossible, Obtenu }

	/// <summary>Avancement d'un succès pendant la partie : stade, part de 0 à 1 et texte court.</summary>
	public readonly record struct AvancementPartie(StadeSucces Stade, float Part, string Texte);

	public class SuiviSucces : ITick, ITickRender, IWorldLoaded, IValidateOrder, IGameOver, INotifyActorDisposing, INotifyGameSaved
	{
		const int TicksParSeconde = 25;
		const int IntervalleSauvegarde = 60 * TicksParSeconde;

		// Durée d'un débarquement (2 min).
		const int DureeDebarquement = 120 * TicksParSeconde;

		// Coût d'un « David » et d'un « Goliath ».
		const int CoutDavid = 200;
		const int CoutGoliath = 2500;

		const string Or = "Ore";
		const int OrMinimum = 400;

		static readonly BitSet<TargetableType> Naval = new("Ship", "Submarine", "WaterActor");
		static readonly char[] Separateurs = { ' ', ',', '.', '!', '?', ';', ':' };

		readonly SuiviSuccesInfo info;
		readonly World world;
		readonly Dictionary<string, long> compteurs = new();
		readonly Dictionary<Player, int> ruptures = new();
		readonly HashSet<Player> adversaires = new();
		readonly Queue<int> victimes = new();
		readonly Dictionary<uint, int> debarquements = new();
		readonly Dictionary<string, string> genres = new();

		HashSet<string> avionsDePouvoirs;
		string[] suivisCarriere = Array.Empty<string>();
		List<DefinitionSucces> restants = new();
		Player moi;
		Dictionary<string, long> dejaNotes;
		bool triche;
		int dejaDecouvertes;
		int casesNomades;
		int orDepart = -1;
		int orRecolte;
		string idPartie;
		string dernierType;
		int dernierOrdre;
		int messagesLus;
		bool actif;
		bool termine;

		// Son de succès en cours, joué en boucle sur ce PC seulement.
		ISound son;
		long finSon;

		public SuiviSucces(Actor self, SuiviSuccesInfo info)
		{
			this.info = info;
			world = self.World;
		}

		// ------------------------------------------------------------------
		// Compteurs
		// ------------------------------------------------------------------
		public long Valeur(string nom) { return compteurs.TryGetValue(nom, out var v) ? v : 0; }

		void Ajouter(string nom, long n = 1) { compteurs[nom] = Valeur(nom) + n; }

		void Fixer(string nom, long v) { compteurs[nom] = v; }

		void Maximum(string nom, long v)
		{
			if (v > Valeur(nom))
				compteurs[nom] = v;
		}

		void Minimum(string nom, long v)
		{
			if (!compteurs.TryGetValue(nom, out var avant) || v < avant)
				compteurs[nom] = v;
		}

		void Observer(Action action)
		{
			if (!actif || termine)
				return;

			try
			{
				action();
			}
			catch (Exception e)
			{
				actif = false;
				Log.Write("debug", $"Succès : suivi arrêté pour cette partie : {e}");
			}
		}

		/// <summary>Événement signalé par un autre trait (diplomatie, gâteau, virement...) pour un joueur.</summary>
		public static void Signaler(Player joueur, string compteur, long n = 1)
		{
			var s = Pour(joueur);
			s?.Observer(() => s.Ajouter(compteur, n));
		}

		/// <summary>Comme Signaler, mais garde le plus grand nombre atteint.</summary>
		public static void SignalerMaximum(Player joueur, string compteur, long n)
		{
			var s = Pour(joueur);
			s?.Observer(() => s.Maximum(compteur, n));
		}

		static SuiviSucces Pour(Player joueur)
		{
			if (joueur == null || joueur != joueur.World.LocalPlayer)
				return null;

			return joueur.World.WorldActor.TraitOrDefault<SuiviSucces>();
		}

		// ------------------------------------------------------------------
		// Début de partie
		// ------------------------------------------------------------------
		void IWorldLoaded.WorldLoaded(World w, OpenRA.Graphics.WorldRenderer wr)
		{
			moi = w.LocalPlayer;
			if (moi == null || w.Type != WorldType.Regular || w.IsReplay || moi.NonCombatant || moi.Spectating
				|| !moi.Playable || w.Map.Visibility.HasFlag(MapVisibility.MissionSelector))
				return;

			actif = true;
			Observer(() =>
			{
				var tous = CatalogueSucces.Tous;
				restants = tous.Where(s => !StockSucces.Debloque(s.Id)).ToList();
				suivisCarriere = tous.SelectMany(s => s.Carriere).Select(c => c.Compteur).Distinct().ToArray();

				var joueurs = string.Join(";", w.Players.Where(p => p.Playable).Select(p => p.InternalName + "=" + p.PlayerName));
				idPartie = CryptoUtil.SHA1Hash($"{w.LobbyInfo.GlobalSettings.RandomSeed}|{w.Map.Uid}|{joueurs}|{moi.InternalName}")[..16];
				dejaNotes = StockSucces.CompteursPartie(idPartie);

				Fixer("pays:" + moi.Faction.InternalName, 1);
				Fixer("rapport.min", 100);
				adversaires.UnionWith(w.Players.Where(p => p != moi && !p.NonCombatant && !p.IsAlliedWith(moi)));
				foreach (var p in w.Players.Where(p => p != moi && (p.Playable || p.IsBot) && !p.NonCombatant))
				{
					if (!Adverse(p))
						Ajouter("allies");
					else
					{
						Ajouter("ennemis");
						Ajouter(p.IsBot ? "ennemis.ia:" + p.BotType : "ennemis.humains");
						Ajouter("ennemis.pays:" + p.Faction.InternalName);
					}
				}

				messagesLus = TextNotificationsManager.Notifications.Count;
			});
		}

		// ------------------------------------------------------------------
		// Relevé chaque seconde
		// ------------------------------------------------------------------
		// Après la victoire, le jeu est souvent en pause : seul l'affichage continue.
		void ITickRender.TickRender(OpenRA.Graphics.WorldRenderer wr, Actor self)
		{
			LireApresFin();

			// Temps réel : le son continue même en pause.
			if (son != null && Game.RunTime >= finSon)
				ArreterSon();
		}

		void ArreterSon()
		{
			if (son != null)
				Game.Sound.StopSound(son);

			son = null;
		}

		void ITick.Tick(Actor self)
		{
			if (!actif || termine)
				return;

			if (orDepart < 0)
				Observer(CompterOr);

			if (world.WorldTick % TicksParSeconde == 0)
				Observer(Relever);

			if (moi.WinState != WinState.Undefined)
				Terminer();
			else if (world.WorldTick % IntervalleSauvegarde == 0 && !world.IsLoadingGameSave)
				Observer(() =>
				{
					NoterPartie();
					StockSucces.Sauver();
				});
		}

		void Relever()
		{
			var temps = world.WorldTick / TicksParSeconde;
			Fixer("temps", temps);

			var ressources = moi.PlayerActor.Trait<PlayerResources>();
			var tresor = ressources.Cash + ressources.Resources;
			Fixer("tresor", tresor);
			Maximum("tresor.max", tresor);
			if (tresor == 0)
				Ajouter("fauche");

			var energie = moi.PlayerActor.TraitOrDefault<PowerManager>()?.ExcessPower ?? 0;
			Fixer("energie", energie);
			if (energie < 0)
				Ajouter("panne");

			var sieste = (world.WorldTick - dernierOrdre) / TicksParSeconde;
			Maximum("sieste.max", sieste);

			foreach (var c in compteurs.Keys.Where(c => c.StartsWith("avoir", StringComparison.Ordinal)).ToList())
				compteurs[c] = 0;

			foreach (var a in world.Actors)
			{
				if (a.Owner != moi || a.IsDead || !a.IsInWorld)
					continue;

				var genre = Genre(a.Info);
				if (genre == null)
					continue;

				Ajouter("avoir:" + a.Info.Name);
				Ajouter(EstUnite(genre) ? "avoir.unite" : genre == "batiment" ? "avoir.batiment" : "avoir.mur");
				if (genre == "vehicule" && a.Info.HasTraitInfo<BaseBuildingInfo>())
					Ajouter("avoir.mcv");

				var xp = a.TraitOrDefault<GainsExperience>();
				if (xp != null && xp.MaxLevel > 0 && xp.Level == xp.MaxLevel)
					Ajouter("avoir.elite");
			}

			Explorer(temps);

			var types = compteurs.Count(c => c.Value > 0 && c.Key.StartsWith("avoir:", StringComparison.Ordinal));
			Fixer("avoir.types", types);
			foreach (var c in compteurs.Where(c => c.Key.StartsWith("avoir", StringComparison.Ordinal)).ToList())
				Maximum("max." + c.Key, c.Value);

			// Rapport de force : mon armée en % de celle de tous mes adversaires, après 5 minutes.
			if (temps >= 300)
			{
				var armee = Armee(moi);
				var adverse = world.Players.Where(p => Adverse(p) && p.WinState != WinState.Lost).Sum(Armee);
				if (adverse > 5000)
					Minimum("rapport.min", armee * 100 / adverse);
			}

			// Même calcul que les statistiques de la partie (mes alliés du départ et moi ; seul : mon score).
			Maximum("score.equipe", world.Players.Where(p => p.Playable && !p.NonCombatant && !Adverse(p))
				.Sum(p => (long)(p.PlayerActor.TraitOrDefault<PlayerStatistics>()?.Experience ?? 0)));

			var diplomatie = world.WorldActor.TraitOrDefault<Diplomatie>();
			if (diplomatie != null)
				Maximum("treves.actives.max", diplomatie.Treves.Count(t => t.J1 == moi || t.J2 == moi));

			LireMessages();
			Verifier();
		}

		// Part de la carte (en %) découverte en nomade : un MCV, au plus une autre unité, aucun bâtiment.
		// Le terrain découvert autrement, ou par un allié, n'est jamais compté.
		void Explorer(int temps)
		{
			if (temps % 2 != 0 || moi.Shroud.ExploreMapEnabled || Valeur("allies") > 0)
				return;

			var cases = world.Map.ProjectedCells;
			var decouvertes = cases.Count(c => moi.Shroud.IsExplored(c));
			var nomade = Valeur("avoir.mcv") == 1 && Valeur("avoir.unite") <= 2 && Valeur("avoir.batiment") == 0;
			if (nomade && decouvertes > dejaDecouvertes)
				casesNomades += decouvertes - dejaDecouvertes;

			dejaDecouvertes = decouvertes;
			Fixer("nomade", casesNomades * 100L / cases.Length);
		}

		// Or présent sur la carte au début, en unités de minerai (sans les gemmes).
		void CompterOr()
		{
			orDepart = 0;
			var couche = world.WorldActor.TraitOrDefault<IResourceLayer>();
			if (couche == null)
				return;

			foreach (var c in world.Map.AllCells)
			{
				var contenu = couche.GetResource(c);
				if (contenu.Type == Or)
					orDepart += contenu.Density;
			}
		}

		// Mes collecteurs seulement, repousse comprise. Une carte presque sans or ne compte pas.
		public void Recolte(Actor a, string type)
		{
			if (a.Owner != moi || type != Or)
				return;

			Observer(() =>
			{
				orRecolte++;
				if (orDepart >= OrMinimum)
					Fixer("or.recolte", orRecolte * 100L / orDepart);
			});
		}

		static long Armee(Player p) { return p.PlayerActor.TraitOrDefault<PlayerStatistics>()?.ArmyValue ?? 0; }

		// On dit « gg » une fois la partie finie : ceux-là comptent aussi (mais pas les autres messages).
		void LireApresFin()
		{
			if (!actif || !termine || triche || messagesLus == TextNotificationsManager.Notifications.Count)
				return;

			try
			{
				var avant = Valeur("chat.gg");
				var ez = Valeur("chat.ez");
				var chat = Valeur("chat");
				LireMessages();
				Fixer("chat.ez", ez);
				Fixer("chat", chat);
				if (Valeur("chat.gg") == avant)
					return;

				Verifier();
				StockSucces.Sauver();
			}
			catch (Exception e)
			{
				actif = false;
				Log.Write("debug", $"Succès : lecture du chat arrêtée : {e}");
			}
		}

		void LireMessages()
		{
			var messages = TextNotificationsManager.Notifications;
			if (messagesLus > messages.Count)
				messagesLus = 0;

			for (; messagesLus < messages.Count; messagesLus++)
			{
				var m = messages[messagesLus];
				if (m.Pool != TextNotificationPool.Chat || m.ClientId != moi.ClientIndex)
					continue;

				Ajouter("chat");
				var mots = m.Text.ToLowerInvariant().Split(Separateurs, StringSplitOptions.RemoveEmptyEntries);
				if (mots.Contains("gg"))
					Ajouter("chat.gg");
				if (mots.Contains("ez") || mots.Contains("facile") || mots.Contains("easy"))
					Ajouter("chat.ez");
			}
		}

		// ------------------------------------------------------------------
		// Unités et bâtiments (SujetSucces)
		// ------------------------------------------------------------------
		// Liste fixée au début : une trêve ne fait pas un ami, et à la fin de la partie le moteur
		// donne tout le monde pour allié.
		bool Adverse(Player p) { return adversaires.Contains(p); }

		// infanterie, vehicule, avion, navire, batiment, mur, ou null (carcasses, décor, caméras...).
		string Genre(ActorInfo a)
		{
			if (genres.TryGetValue(a.Name, out var g))
				return g;

			if (a.HasTraitInfo<HuskInfo>() || a.Name.EndsWith(".husk", StringComparison.OrdinalIgnoreCase))
				g = null;
			else if (a.HasTraitInfo<LineBuildInfo>() || a.HasTraitInfo<LineBuildNodeInfo>())
				g = "mur";
			else if (a.HasTraitInfo<BuildingInfo>())
				g = "batiment";
			else if (a.HasTraitInfo<AircraftInfo>())
				g = "avion";
			else if (a.HasTraitInfo<WithInfantryBodyInfo>())
				g = "infanterie";
			else if (!a.HasTraitInfo<MobileInfo>())
				g = null;
			else
				g = a.GetAllTargetTypes().Overlaps(Naval) ? "navire" : "vehicule";

			return genres[a.Name] = g;
		}

		// Type de dégâts propre à la bombe atomique (common/weapons.yaml).
		static readonly BitSet<DamageType> Atomique = new("Atomique");
		static readonly HashSet<string> Ingenieurs = new() { "e6", "ingenieur.cpc" };

		// Qui a détruit : terre, mer, air, pouvoir (pouvoir spécial), defense ou divers (mine, baril...).
		string Arme(Actor tueur)
		{
			if (tueur == moi.PlayerActor || AvionsDePouvoirs.Contains(tueur.Info.Name))
				return "pouvoir";

			switch (Genre(tueur.Info))
			{
				case "infanterie":
				case "vehicule":
					return "terre";
				case "navire":
					return "mer";
				case "avion":
					return "air";

				// Les missiles d'un pouvoir partent au nom du bâtiment qui le donne.
				case "batiment":
					return tueur.Info.HasTraitInfo<SupportPowerInfo>() && !tueur.Info.HasTraitInfo<AttackBaseInfo>() ? "pouvoir" : "defense";
				default:
					return "divers";
			}
		}

		// Appareils envoyés par un pouvoir (bombardier, drones, chasseurs...), jamais ceux qu'on construit.
		HashSet<string> AvionsDePouvoirs => avionsDePouvoirs ??= world.Map.Rules.Actors.Values
			.SelectMany(a => a.TraitInfos<SupportPowerInfo>())
			.Select(p => p.GetType().GetField("UnitType")?.GetValue(p) as string)
			.Where(n => n != null)
			.Select(n => n.ToLowerInvariant())
			.Where(n => world.Map.Rules.Actors.TryGetValue(n, out var a) && !a.HasTraitInfo<BuildableInfo>())
			.ToHashSet();

		static bool EstUnite(string genre) { return genre != null && genre != "batiment" && genre != "mur"; }

		public void Cree(Actor a)
		{
			// Les unités de départ et les acteurs de la carte ne comptent pas.
			if (a.Owner != moi || world.WorldTick < TicksParSeconde)
				return;

			Observer(() =>
			{
				var genre = Genre(a.Info);
				if (genre == null)
					return;

				Ajouter("produits:" + a.Info.Name);
				Ajouter("produits." + genre);
				if (EstUnite(genre))
					Ajouter("produits.unite");
			});
		}

		public void Detruit(Actor victime, AttackInfo e)
		{
			var tueur = e.Attacker;
			var aMoi = victime.Owner == moi;
			var parMoi = tueur != null && tueur.Owner == moi;
			if (!aMoi && !parMoi)
				return;

			Observer(() =>
			{
				var genre = Genre(victime.Info);
				if (genre == null || genre == "mur")
					return;

				if (aMoi)
				{
					Ajouter("perdus:" + victime.Info.Name);
					Ajouter("perdus." + genre);
					if (EstUnite(genre))
						Ajouter("perdus.unite");

					if (victime.CurrentActivity is MangerGateau)
						Ajouter("perdus.gateau");

					if (parMoi && tueur != victime)
						Ajouter("tues.moi");

					return;
				}

				if (victime.Owner.NonCombatant)
				{
					if (genre == "infanterie")
						Ajouter("tues.civil");

					return;
				}

				if (!Adverse(victime.Owner))
				{
					Ajouter("tues.allie");
					return;
				}

				if (Valeur("tues") + Valeur("perdus.unite") + Valeur("perdus.batiment") == 0)
					Ajouter("premier.sang");

				if (Valeur("tues") == 0)
					Fixer("premier.tue", world.WorldTick / TicksParSeconde);

				Ajouter("tues");
				Ajouter("tues:" + victime.Info.Name);
				Ajouter("tues." + genre);
				Ajouter("tues_par:" + tueur.Info.Name);
				Ajouter("tues.arme." + Arme(tueur));
				if (Ingenieurs.Contains(victime.Info.Name) && e.Damage.DamageTypes.Overlaps(Atomique))
					Ajouter("tues.atome.ingenieur");

				if (EstUnite(genre))
					Ajouter("tues.unite");

				var cout = victime.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;
				var coutTueur = tueur.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? int.MaxValue;
				if (EstUnite(genre) && cout >= CoutGoliath && coutTueur <= CoutDavid)
					Ajouter("david");

				if (ruptures.TryGetValue(victime.Owner, out var rupture) && world.WorldTick - rupture <= info.DelaiTrahison)
					Ajouter("trahison.tues");

				victimes.Enqueue(world.WorldTick);
				while (victimes.Count > 0 && world.WorldTick - victimes.Peek() > 2 * TicksParSeconde)
					victimes.Dequeue();

				Maximum("tues.serie", victimes.Count);
			});
		}

		public void Ecrase(Actor victime, Actor ecraseur)
		{
			if (ecraseur == null || ecraseur.Owner != moi || victime.Owner == moi)
				return;

			Observer(() =>
			{
				if (!Adverse(victime.Owner) || Genre(victime.Info) == null)
					return;

				Ajouter("ecrases");
				Ajouter("ecrases_par:" + ecraseur.Info.Name);
			});
		}

		public void Capture(Actor cible, Actor captureur, Player avant, Player apres)
		{
			if (apres != moi && avant != moi)
				return;

			Observer(() =>
			{
				var genre = Genre(cible.Info);
				if (genre == null)
					return;

				if (avant == moi)
				{
					Ajouter("voles");
					Ajouter("voles:" + cible.Info.Name);
					return;
				}

				if (!Adverse(avant))
				{
					Ajouter("captures.neutre");
					return;
				}

				Ajouter("captures." + genre);
				Ajouter("captures:" + cible.Info.Name);
				Ajouter("captures_par:" + captureur.Info.Name);
			});
		}

		public void ChangeCamp(Actor a, Player avant, Player apres)
		{
			if (apres != moi || avant == moi)
				return;

			Observer(() =>
			{
				if (Adverse(avant) && Genre(a.Info) != null)
					Ajouter("ralliements");
			});
		}

		public void Infiltre(Actor cible, Actor espion)
		{
			if (espion.Owner == moi)
				Observer(() => Ajouter("infiltrations"));
		}

		// Un débarquement : les barges différentes qui ont déposé une unité depuis DureeDebarquement.
		public void Debarque(Actor barge, Actor passager)
		{
			if (barge.Owner != moi || barge.IsDead)
				return;

			Observer(() =>
			{
				if (Genre(barge.Info) != "navire" || Genre(passager.Info) == null)
					return;

				var limite = world.WorldTick - DureeDebarquement;
				debarquements[barge.ActorID] = world.WorldTick;
				foreach (var id in debarquements.Where(d => d.Value < limite).Select(d => d.Key).ToList())
					debarquements.Remove(id);

				Maximum("debarquement.max", debarquements.Count);
			});
		}

		public void Parachute(Actor a)
		{
			if (a.Owner != moi)
				return;

			Observer(() =>
			{
				if (EstUnite(Genre(a.Info)))
					Ajouter("parachutes");
			});
		}

		public void Vendu(Actor a)
		{
			if (a.Owner != moi)
				return;

			Observer(() =>
			{
				var genre = Genre(a.Info);
				if (genre == null || genre == "mur")
					return;

				Ajouter("vendus");
				Ajouter("vendus:" + a.Info.Name);
			});
		}

		// ------------------------------------------------------------------
		// Diplomatie
		// ------------------------------------------------------------------
		public static void TreveRompue(Player par, Player victime, int age)
		{
			var s = Pour(par);
			s?.Observer(() =>
			{
				s.Ajouter("treves.rompues");
				if (age <= 30 * TicksParSeconde)
					s.Ajouter("treves.eclair");
			});

			Signaler(victime, "treves.trahies");
		}

		/// <summary>Reprise de la guerre après une rupture : les victimes de l'attaque éclair comptent.</summary>
		public static void GuerreReprise(Player par, Player victime)
		{
			var s = Pour(par);
			s?.Observer(() => s.ruptures[victime] = s.world.WorldTick);
		}

		public static void TreveSignee(Player joueur, int minutes)
		{
			var s = Pour(joueur);
			s?.Observer(() =>
			{
				if (s.Valeur("treves") == 0)
					s.Fixer("treve.premiere", s.world.WorldTick / TicksParSeconde);

				s.Ajouter("treves");
				s.Ajouter("treves.minutes", minutes);
			});
		}

		// ------------------------------------------------------------------
		// Ordres (vus par tous, sans jamais en refuser)
		// ------------------------------------------------------------------
		bool IValidateOrder.OrderValidation(OrderManager orderManager, World w, int clientId, Order order)
		{
			// Avant tout filtre : le menu debug de n'importe quel joueur compte.
			SurveillerDebug(order);

			if (!actif || termine || clientId != moi.ClientIndex)
				return true;

			Observer(() =>
			{
				var sujet = order.Subject ?? order.GroupedActors?.FirstOrDefault();
				if (sujet == null || sujet.Owner != moi || order.IsImmediate)
					return;

				// Un ordre donné à un groupe arrive une fois par unité : il ne compte qu'une fois.
				if (dernierOrdre == w.WorldTick && dernierType == order.OrderString)
					return;

				dernierOrdre = w.WorldTick;
				dernierType = order.OrderString;
				Ajouter("ordres");
				Ajouter("ordres:" + order.OrderString.ToLowerInvariant());

				if (sujet == moi.PlayerActor)
				{
					var pouvoirs = moi.PlayerActor.TraitOrDefault<SupportPowerManager>();
					if (pouvoirs != null && pouvoirs.Powers.TryGetValue(order.OrderString, out var p) && p.Ready)
					{
						Ajouter("pouvoirs");
						Ajouter("pouvoir:" + p.Info.OrderName.ToLowerInvariant());
					}
				}
			});

			return true;
		}

		void INotifyGameSaved.GameSaved(World w) { Observer(() => Ajouter("sauvegardes")); }

		// ------------------------------------------------------------------
		// Fin de partie
		// ------------------------------------------------------------------
		void IGameOver.GameOver(World w)
		{
			// Une désynchronisation termine aussi la partie, mais n'est signalée qu'après : elle ne compte pas.
			Game.RunAfterTick(() =>
			{
				if (!ReprisePartie.EstDesynchronisee(w) && moi != null && moi.WinState != WinState.Undefined)
					Terminer();
			});
		}

		// Partie quittée (menu, fermeture du jeu) avant la fin.
		void INotifyActorDisposing.Disposing(Actor self)
		{
			LireApresFin();
			if (actif && !termine && !world.IsLoadingGameSave && !ReprisePartie.EstDesynchronisee(world))
				Terminer();

			ArreterSon();
		}

		void Terminer()
		{
			Observer(() =>
			{
				if (triche)
					return;

				var temps = world.WorldTick / TicksParSeconde;
				var gagne = moi.WinState == WinState.Won;
				var perdu = moi.WinState == WinState.Lost;
				var abandon = !gagne && (!perdu || Valeur("ordres:surrender") > 0);
				var maintenant = DateTime.Now;

				// Quitter juste après avoir sauvegardé, ce n'est pas abandonner.
				if (!gagne && !perdu && Valeur("sauvegardes") > 0)
					abandon = false;

				Fixer("temps", temps);
				Fixer("heure", maintenant.Hour);
				Fixer("jour", maintenant.Day);
				Fixer("mois", maintenant.Month);
				Fixer("semaine", (int)maintenant.DayOfWeek);
				Fixer("fin", gagne || perdu ? 1 : 0);
				if (gagne || perdu)
				{
					Fixer("parties", 1);
					Fixer("minutes", temps / 60);
				}

				if (gagne)
				{
					Fixer("victoire", 1);
					Fixer("victoires", 1);
					Fixer("victoires:" + moi.Faction.InternalName, 1);
					foreach (var p in world.Players.Where(p => p.IsBot && Adverse(p)))
						Fixer("victoires.ia:" + p.BotType, 1);
				}

				if (perdu)
				{
					Fixer("defaite", 1);
					Fixer("defaites", 1);
				}

				if (abandon)
				{
					Fixer("abandon", 1);
					Fixer("abandons", 1);
				}

				LireMessages();
				NoterPartie();
				Verifier();
				StockSucces.Sauver();
			});

			termine = true;
		}

		// ------------------------------------------------------------------
		// Déblocage
		// ------------------------------------------------------------------
		// Menu ou commandes debug utilisés, par n'importe quel joueur : plus aucun succès dans cette
		// partie, et sa progression est retirée. Sans exception, contrairement au classement Elo.
		void SurveillerDebug(Order order)
		{
			if (triche || !actif || order.OrderString == null || !order.OrderString.StartsWith("Dev", StringComparison.Ordinal))
				return;

			// DevLevelUp vise une unité, les autres le joueur. Refusés si la triche n'est pas permise.
			var joueur = order.Subject?.Owner?.PlayerActor;
			if (joueur?.TraitOrDefault<DeveloperMode>()?.Enabled != true)
				return;

			triche = true;
			StockSucces.RetablirPartie(idPartie, dejaNotes);
			if (!world.IsLoadingGameSave)
				TextNotificationsManager.AddSystemLine("Succès", "Menu debug utilisé : aucun succès ne sera reçu dans cette partie.");
		}

		// ------------------------------------------------------------------
		// Avancement en direct (panneau « Succès » en partie, SuccesPartieLogic) : lecture seule
		// ------------------------------------------------------------------
		static readonly HashSet<string> CompteursFin = new() { "victoire", "defaite", "abandon", "fin" };
		static readonly HashSet<string> CompteursDate = new() { "heure", "jour", "mois", "semaine" };
		static readonly HashSet<string> CompteursSecondes = new() { "temps", "fauche", "panne", "sieste.max" };

		/// <summary>Succès suivis dans cette partie (faux pour un spectateur, une rediffusion ou une mission).</summary>
		public bool Suivi => actif;

		/// <summary>Menu debug utilisé : plus aucun succès dans cette partie.</summary>
		public bool Triche => triche;

		static bool Fixe(string c) { return c == "allies" || c.StartsWith("ennemis", StringComparison.Ordinal) || c.StartsWith("pays:", StringComparison.Ordinal); }

		// Ceux-là montent et descendent : une limite dépassée peut encore être rattrapée.
		static bool Variable(string c) { return c == "tresor" || c == "energie" || c == "rapport.min" || c.StartsWith("avoir", StringComparison.Ordinal); }

		static string Nombre(string compteur, long v)
		{
			if (CompteursSecondes.Contains(compteur))
				return $"{v / 60}:{v % 60:00}";

			if (compteur == "minutes")
				return $"{v / 60} h";

			return compteur == "or.recolte" || compteur == "nomade" || compteur == "rapport.min" ? $"{v} %" : v.ToString();
		}

		// Condition de partie devenue impossible à remplir.
		bool Perdue(ClauseSucces c)
		{
			var v = Valeur(c.Compteur);
			if (CompteursDate.Contains(c.Compteur))
				return false;

			if (CompteursFin.Contains(c.Compteur))
				return (c.Compteur == "victoire" && moi.WinState == WinState.Lost) || (c.Compteur == "defaite" && moi.WinState == WinState.Won);

			if (c.Operateur == ">=")
				return !c.Vraie(v) && ((c.Compteur == "premier.sang" && Valeur("tues") + Valeur("perdus.unite") + Valeur("perdus.batiment") > 0)
					|| (c.Compteur == "nomade" && (Valeur("allies") > 0 || moi.Shroud.ExploreMapEnabled))
					|| (c.Compteur == "or.recolte" && orDepart >= 0 && orDepart < OrMinimum));

			// Délai déjà passé sans que la première trêve soit signée.
			if (c.Compteur == "treve.premiere" && v == 0)
				return Valeur("temps") > c.Valeur;

			return !Variable(c.Compteur) && v > c.Valeur;
		}

		/// <summary>Où en est un succès en ce moment, partie en cours comprise.</summary>
		public AvancementPartie Avancement(DefinitionSucces s)
		{
			if (StockSucces.Debloque(s.Id))
				return new AvancementPartie(StadeSucces.Obtenu, 1, "");

			if (s.Partie.Any(c => Fixe(c.Compteur) && !c.Vraie(Valeur(c.Compteur))))
				return new AvancementPartie(StadeSucces.Impossible, 0, "Pas dans cette partie");

			if (s.Partie.Any(Perdue))
				return new AvancementPartie(StadeSucces.Impossible, 0, "Raté cette fois");

			// Ce qui se compte : « 12 / 30 ».
			var comptes = s.Partie.Where(c => c.Operateur == ">=" && !Fixe(c.Compteur) && !CompteursFin.Contains(c.Compteur) && !CompteursDate.Contains(c.Compteur))
				.Select(c => (Clause: c, Valeur: Valeur(c.Compteur)))
				.Concat(s.Carriere.Where(c => c.Operateur == ">=").Select(c => (Clause: c, Valeur: StockSucces.Carriere(c.Compteur))))
				.ToList();

			var part = comptes.Count == 0 ? 0 : comptes.Average(c => Math.Clamp((float)c.Valeur / c.Clause.Valeur, 0, 1));
			string texte;
			if (comptes.Count > 1 && comptes.All(c => c.Clause.Valeur == 1))
				texte = $"{comptes.Count(c => c.Valeur >= 1)} / {comptes.Count}";
			else
				texte = string.Join("  -  ", comptes.Select(c =>
					$"{Nombre(c.Clause.Compteur, Math.Min(c.Valeur, c.Clause.Valeur))} / {Nombre(c.Clause.Compteur, c.Clause.Valeur)}"));

			if (s.Carriere.Length > 0 && comptes.Count == 1)
				texte += " au total";

			// Conditions qui montent et descendent : « 34 (il faut 1) ».
			var autres = s.Partie.Where(c => c.Operateur != ">=" && Variable(c.Compteur) && !c.Vraie(Valeur(c.Compteur))).ToList();
			if (autres.Count > 0)
			{
				if (comptes.All(c => c.Clause.Vraie(c.Valeur)))
					texte = string.Join("  -  ", autres.Select(c => $"{Nombre(c.Compteur, Valeur(c.Compteur))} (il faut {Nombre(c.Compteur, c.Valeur)})"));

				return new AvancementPartie(StadeSucces.EnCours, comptes.Count == 0 ? 0 : Math.Min(part, 0.9f), texte);
			}

			if (comptes.Any(c => !c.Clause.Vraie(c.Valeur)))
				return new AvancementPartie(StadeSucces.EnCours, part, texte);

			if (s.Partie.Any(c => CompteursDate.Contains(c.Compteur)))
				return new AvancementPartie(StadeSucces.EnCours, 0, "Selon l'heure de fin");

			// Tout le reste est rempli : il ne manque que la fin de la partie.
			var fin = s.Partie.FirstOrDefault(c => CompteursFin.Contains(c.Compteur))?.Compteur;
			if (fin == null)
				return new AvancementPartie(StadeSucces.EnCours, 1, texte);

			var reste = fin == "victoire" ? "Reste à gagner" : fin == "defaite" ? "Reste à perdre" : fin == "abandon" ? "Reste à abandonner" : "Reste à finir la partie";
			return new AvancementPartie(StadeSucces.ResteLaFin, comptes.Count > 0 ? 1 : 0.5f, reste);
		}

		void NoterPartie()
		{
			if (!triche)
				StockSucces.NoterPartie(idPartie, suivisCarriere.Select(c => new KeyValuePair<string, long>(c, Valeur(c))));
		}

		void Verifier()
		{
			if (world.IsLoadingGameSave || triche)
				return;

			var gagnes = restants.Where(s => s.Partie.All(c => c.Vraie(Valeur(c.Compteur)))).ToList();
			NoterPartie();

			foreach (var s in gagnes)
			{
				if (!s.Carriere.All(c => c.Vraie(StockSucces.Carriere(c.Compteur))))
					continue;

				restants.Remove(s);
				StockSucces.Debloquer(s);
				TextNotificationsManager.AddSystemLine("Succès", $"{s.Titre} — {s.Objectif}");
				if (s.Son.Length > 0)
				{
					ArreterSon();
					son = Game.Sound.PlayLooped(SoundType.UI, s.Son);
					finSon = Game.RunTime + s.DureeSon * 1000L;
				}
			}
		}
	}

	[Desc("Reports what happens to this actor to " + nameof(SuiviSucces) + ".")]
	public class SujetSuccesInfo : TraitInfo<SujetSucces> { }

	public class SujetSucces : INotifyCreated, INotifyKilled, INotifyCapture, INotifyOwnerChanged,
		INotifyInfiltrated, INotifySold, INotifyCrushed, INotifyPassengerExited, INotifyParachute, INotifyHarvesterAction
	{
		SuiviSucces suivi;

		void INotifyCreated.Created(Actor self)
		{
			suivi = self.World.WorldActor?.TraitOrDefault<SuiviSucces>();
			suivi?.Cree(self);
		}

		void INotifyKilled.Killed(Actor self, AttackInfo e) { suivi?.Detruit(self, e); }

		void INotifyCapture.OnCapture(Actor self, Actor captor, Player oldOwner, Player newOwner, BitSet<CaptureType> captureTypes)
		{
			suivi?.Capture(self, captor, oldOwner, newOwner);
		}

		void INotifyOwnerChanged.OnOwnerChanged(Actor self, Player oldOwner, Player newOwner)
		{
			suivi?.ChangeCamp(self, oldOwner, newOwner);
		}

		void INotifyInfiltrated.Infiltrated(Actor self, Actor infiltrator, BitSet<TargetableType> types)
		{
			suivi?.Infiltre(self, infiltrator);
		}

		void INotifyPassengerExited.OnPassengerExited(Actor self, Actor passenger) { suivi?.Debarque(self, passenger); }

		void INotifyParachute.OnParachute(Actor self) { }

		void INotifyParachute.OnLanded(Actor self) { suivi?.Parachute(self); }

		void INotifySold.Selling(Actor self) { }

		void INotifySold.Sold(Actor self) { suivi?.Vendu(self); }

		void INotifyCrushed.OnCrush(Actor self, Actor crusher, BitSet<CrushClass> crushClasses) { suivi?.Ecrase(self, crusher); }

		void INotifyCrushed.WarnCrush(Actor self, Actor crusher, BitSet<CrushClass> crushClasses) { }

		void INotifyHarvesterAction.Harvested(Actor self, string resourceType) { suivi?.Recolte(self, resourceType); }

		void INotifyHarvesterAction.MovingToResources(Actor self, CPos targetCell) { }

		void INotifyHarvesterAction.MovingToRefinery(Actor self, Actor refineryActor) { }

		void INotifyHarvesterAction.MovementCancelled(Actor self) { }
	}
}
