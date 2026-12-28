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

using System.Collections.Generic;
using System.Linq;
using OpenRA.Activities;
using OpenRA.Graphics;
using OpenRA.Mods.Common.Graphics;
using OpenRA.Mods.Common.Traits;
using OpenRA.Network;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Diplomatie entre joueurs (interface : DiplomatieLogic, drapeau blanc en haut à gauche).
	//
	// Cessez-le-feu : un joueur propose une durée à un ennemi, qui accepte ou refuse. Pendant la
	// trêve, les deux joueurs sont « neutres » l'un pour l'autre (on retire chacun du masque
	// d'ennemis de l'autre) : plus de tir automatique, et tout ordre visant une unité ou un
	// bâtiment de l'autre (attaque forcée, capture, espionnage...) est refusé (IValidateOrder).
	// L'infanterie des deux joueurs ne peut plus être écrasée (ProtectionTreve). Chacun peut
	// rompre la trêve : les hostilités reprennent après un préavis annoncé aux deux.
	//
	// Ce qui rend la trêve sérieuse :
	// - caution : chacun la verse à la signature et la récupère si personne ne trahit ; celle du
	//   traître va à la victime. Une IA verse ce qu'elle a, dans la limite de la caution ;
	// - zone interdite autour des bâtiments de l'autre (ZoneTreve.cs), pouvoirs spéciaux compris ;
	// - préavis d'autant plus long que la trêve l'est ; la victime voit les unités du traître ;
	// - casus belli : qui laisse des unités dans la zone de l'autre lui permet de rompre sans
	//   être un traître, et perd sa caution s'il le fait ;
	// - réputation (0 à 100) : baisse à chaque trahison, remonte à chaque trêve tenue ; plus elle
	//   est basse, moins les IA acceptent.
	//
	// Énergie : un joueur propose de vendre X MW à un allié ou à un ennemi en trêve. Accepté, le
	// contrat fait passer l'énergie d'un transformateur du vendeur à un transformateur de
	// l'acheteur, s'ils sont reliés par des lignes haute tension (ReseauElectrique.cs) ; l'acheteur
	// paie chaque seconde (Prix $ pour 10 MW et par minute). Le contrat s'arrête à la fin de la
	// trêve, si l'acheteur ne peut plus payer, ou à la demande de l'un des deux.
	//
	// Tout passe par des ordres (OrdresDiplomatie sur l'acteur joueur) : l'état est le même chez
	// tous les clients. Les IA répondent seules aux propositions qu'on leur fait.

	public enum TypeProposition { Treve, Energie }

	public class Proposition
	{
		public TypeProposition Type;
		public Player De;
		public Player A;
		public int Valeur;
		public int Expire;
		public int DecisionIA = -1;
	}

	public class Treve
	{
		public Player J1;
		public Player J2;
		public int Debut;
		public int Fin;
		public int Rupture = -1;
		public Player RompuePar;
		public int Preavis;
		public int Caution1;
		public int Caution2;
		public ZoneTreve Zone;

		// Fin du casus belli de chacun contre l'autre.
		public int CasusBelli1 = -1;
		public int CasusBelli2 = -1;

		// Clé du dévoilement des unités du traître chez la victime.
		public readonly object Devoilement = new();

		public bool CasusBelli(Player p, int tick) { return tick < (p == J1 ? CasusBelli1 : CasusBelli2); }

		public bool Concerne(Player a, Player b) { return (J1 == a && J2 == b) || (J1 == b && J2 == a); }

		public Player Autre(Player p) { return p == J1 ? J2 : J1; }
	}

	public class ContratEnergie
	{
		public Player Vendeur;
		public Player Acheteur;
		public int MW;
		public bool Relie;
		public int Reste;
	}

	[TraitLocation(SystemActors.World)]
	[Desc("Ceasefires between enemies and energy sales between players (see DiplomatieLogic).")]
	public class DiplomatieInfo : TraitInfo
	{
		[Desc("Ceasefire durations that can be proposed, in minutes.")]
		public readonly int[] Durees = { 2, 5, 10 };

		[Desc("Notice (ticks) before hostilities resume when a ceasefire is broken, for each of Durees.")]
		public readonly int[] Preavis = { 750, 1250, 2250 };

		[Desc("Deposit, in $, paid by each side. Given back unless one of them betrays the other.")]
		public readonly int Caution = 3000;

		[Desc("Cells closer than this to the other side's buildings are off limits during a ceasefire.")]
		public readonly int RayonZone = 12;

		[Desc("Time (ticks) given to units already in the forbidden zone to leave it.")]
		public readonly int DelaiSortie = 750;

		[Desc("A casus belli lasts this long (ticks) after the last offending unit has left.")]
		public readonly int DureeCasusBelli = 1500;

		[Desc("Delay (ticks) between two attempts to send back a unit that entered the zone.")]
		public readonly int IntervalleRenvoi = 50;

		[Desc("Reputation (0-100) lost by a traitor, lost by a trespasser, gained by keeping a ceasefire.")]
		public readonly int ReputationTrahison = 25;
		public readonly int ReputationViolation = 10;
		public readonly int ReputationTenue = 10;

		[Desc("AIs always refuse a ceasefire at or below this reputation.")]
		public readonly int ReputationRefusIA = 25;

		[Desc("A proposal not answered within this delay (ticks) expires.")]
		public readonly int DelaiProposition = 1500;

		[Desc("Price, in $, of 10 MW for one minute.")]
		public readonly int Prix = 11;

		[Desc("Energy is sold in steps of this many MW.")]
		public readonly int PasEnergie = 10;

		[Desc("Largest amount of energy that can be sold in one contract.")]
		public readonly int MaxEnergie = 500;

		[Desc("Delay (ticks) before an AI answers a proposal.")]
		public readonly int DelaiReponseIA = 75;

		[Desc("An AI accepts a ceasefire unless its army is worth more than this percentage of the proposer's" +
			" (scaled down by the proposer's reputation).")]
		public readonly int SeuilArmeeIA = 125;

		public override object Create(ActorInitializer init) { return new Diplomatie(init.Self, this); }
	}

	public class Diplomatie : ITick, IValidateOrder, IRenderAnnotations
	{
		public const string OrderName = "FictifsDiplomatie";
		public const int TicksParSeconde = 25;

		public readonly DiplomatieInfo Info;
		readonly World world;
		readonly List<Proposition> propositions = new();
		readonly List<Treve> treves = new();
		readonly List<ContratEnergie> contrats = new();
		readonly Dictionary<Player, int> reputations = new();
		readonly Dictionary<Player, int> dernierRefus = new();
		int ticks;

		public Diplomatie(Actor self, DiplomatieInfo info)
		{
			Info = info;
			world = self.World;
		}

		public int Tick => ticks;

		public IEnumerable<Proposition> Propositions => propositions;

		public IEnumerable<Treve> Treves => treves;

		public IEnumerable<ContratEnergie> Contrats => contrats;

		// Prix par minute d'un contrat, en dixièmes de dollar (10 MW à 11 $ : 110 pour 100 MW → 11,0 $).
		public int PrixParMinuteDixiemes(int mw) { return mw * Info.Prix; }

		public static string FormatDollars(int dixiemes)
		{
			return dixiemes % 10 == 0 ? $"{dixiemes / 10} $" : $"{dixiemes / 10},{dixiemes % 10} $";
		}

		public static Order Ordre(Player de, Player autre, string action, int valeur = 0)
		{
			return new Order(OrderName, de.PlayerActor, false)
			{
				ExtraData = autre.PlayerActor.ActorID,
				TargetString = action + ":" + valeur,
			};
		}

		public static bool Actif(Player p)
		{
			return p != null && !p.NonCombatant && !p.Spectating && p.WinState != WinState.Lost
				&& p.PlayerActor != null && !p.PlayerActor.Disposed;
		}

		// Joueurs avec qui l'on peut avoir une relation diplomatique.
		public IEnumerable<Player> Autres(Player moi)
		{
			return world.Players.Where(p => p != moi && Actif(p) && p.PlayerActor.TraitOrDefault<OrdresDiplomatie>() != null);
		}

		public Treve TreveEntre(Player a, Player b)
		{
			return treves.FirstOrDefault(t => t.Concerne(a, b));
		}

		public bool EnTreve(Player a, Player b) { return a != b && TreveEntre(a, b) != null; }

		public bool ATreve(Player p) { return treves.Any(t => t.J1 == p || t.J2 == p); }

		public bool Allies(Player a, Player b) { return a.IsAlliedWith(b) && b.IsAlliedWith(a); }

		public bool Ennemis(Player a, Player b)
		{
			return a.RelationshipWith(b) == PlayerRelationship.Enemy && b.RelationshipWith(a) == PlayerRelationship.Enemy;
		}

		public bool PeutCommercer(Player a, Player b)
		{
			return a != b && Actif(a) && Actif(b) && (Allies(a, b) || EnTreve(a, b));
		}

		public int Reputation(Player p) { return reputations.TryGetValue(p, out var v) ? v : 100; }

		void ChangerReputation(Player p, int delta) { reputations[p] = (Reputation(p) + delta).Clamp(0, 100); }

		public static string NomReputation(int reputation)
		{
			return reputation > 75 ? "Fiable" : reputation > 50 ? "Douteux" : reputation > 25 ? "Parjure"
				: reputation > 0 ? "Traître" : "Judas";
		}

		/// <summary>Le joueur a-t-il de quoi verser la caution ? Une IA verse ce qu'elle a.</summary>
		public bool PeutPayerCaution(Player p)
		{
			return p.IsBot || p.PlayerActor.Trait<PlayerResources>().GetCashAndResources() >= Info.Caution;
		}

		public int DelaiPour(Treve t, Player p) { return t.CasusBelli(p, ticks) ? Info.Preavis[0] : t.Preavis; }

		/// <summary>Trop tard pour rompre si la trêve finit avant le préavis.</summary>
		public bool PeutRompre(Treve t, Player p) { return t.Rupture < 0 && ticks + DelaiPour(t, p) < t.Fin; }

		public Proposition PropositionDe(Player de, Player a, TypeProposition type)
		{
			return propositions.FirstOrDefault(p => p.Type == type && p.De == de && p.A == a);
		}

		public ContratEnergie ContratDe(Player vendeur, Player acheteur)
		{
			return contrats.FirstOrDefault(c => c.Vendeur == vendeur && c.Acheteur == acheteur);
		}

		public bool PeutProposerTreve(Player de, Player a)
		{
			return Actif(de) && Actif(a) && de != a && Ennemis(de, a) && !EnTreve(de, a);
		}

		public bool PeutProposerEnergie(Player de, Player a)
		{
			return PeutCommercer(de, a) && ContratDe(de, a) == null;
		}

		static void Message(Player p, string texte) { TextNotificationsManager.AddTransientLine(texte, p); }

		void Signal(Player p)
		{
			Game.Sound.PlayNotification(world.Map.Rules, p, "Sounds", "Beacon", null);
		}

		static string Duree(int ticks)
		{
			var s = (ticks + TicksParSeconde - 1) / TicksParSeconde;
			return $"{s / 60}:{s % 60:D2}";
		}

		public static string DureeRestante(int ticks) { return Duree(System.Math.Max(0, ticks)); }

		// ------------------------------------------------------------------
		// Ordres
		// ------------------------------------------------------------------
		public void Resoudre(Player de, Order order)
		{
			if (!Actif(de) || string.IsNullOrEmpty(order.TargetString))
				return;

			var autre = world.Players.FirstOrDefault(p => p.PlayerActor != null && p.PlayerActor.ActorID == order.ExtraData);
			if (autre == null || autre == de || !Actif(autre))
				return;

			var parts = order.TargetString.Split(':');
			var action = parts[0];
			var valeur = parts.Length > 1 && int.TryParse(parts[1], out var v) ? v : 0;

			switch (action)
			{
				case "treve-proposer":
					if (!PeutProposerTreve(de, autre) || !Info.Durees.Contains(valeur))
						return;

					if (!PeutPayerCaution(de))
					{
						Message(de, $"Il faut {Info.Caution} $ de caution pour proposer un cessez-le-feu.");
						return;
					}

					// Deux propositions croisées valent accord sur la plus courte.
					var croisee = PropositionDe(autre, de, TypeProposition.Treve);
					if (croisee != null)
					{
						propositions.Remove(croisee);
						CommencerTreve(de, autre, System.Math.Min(valeur, croisee.Valeur));
						return;
					}

					propositions.RemoveAll(p => p.Type == TypeProposition.Treve && p.De == de && p.A == autre);
					Ajouter(new Proposition { Type = TypeProposition.Treve, De = de, A = autre, Valeur = valeur });
					SuiviSucces.Signaler(de, "treves.propositions");
					Message(de, $"Proposition de cessez-le-feu de {valeur} min envoyée à {autre.PlayerName}.");
					Message(autre, $"{de.PlayerName} propose un cessez-le-feu de {valeur} min (drapeau blanc en haut à gauche).");
					Signal(autre);
					break;

				case "treve-accepter":
				{
					var p = PropositionDe(autre, de, TypeProposition.Treve);
					if (p == null)
						return;

					// La proposition reste ouverte : il peut encore réunir la somme.
					if (!PeutPayerCaution(de))
					{
						Message(de, $"Il faut {Info.Caution} $ de caution pour accepter ce cessez-le-feu.");
						return;
					}

					propositions.Remove(p);
					if (PeutProposerTreve(autre, de))
						CommencerTreve(autre, de, p.Valeur);
					break;
				}

				case "treve-refuser":
				{
					var p = PropositionDe(autre, de, TypeProposition.Treve);
					if (p == null)
						return;

					propositions.Remove(p);
					SuiviSucces.Signaler(autre, "treves.refus.recus");
					SuiviSucces.Signaler(de, "treves.refus.donnes");
					Message(autre, $"{de.PlayerName} refuse le cessez-le-feu.");
					Message(de, $"Cessez-le-feu de {autre.PlayerName} refusé.");
					break;
				}

				case "treve-annuler":
					if (propositions.RemoveAll(p => p.Type == TypeProposition.Treve && p.De == de && p.A == autre) > 0)
						Message(autre, $"{de.PlayerName} retire sa proposition de cessez-le-feu.");
					break;

				case "treve-rompre":
				{
					var t = TreveEntre(de, autre);
					if (t == null || !PeutRompre(t, de))
						return;

					Rompre(t, de, autre);
					Signal(autre);
					break;
				}

				case "energie-proposer":
					if (!PeutProposerEnergie(de, autre) || valeur <= 0 || valeur > Info.MaxEnergie || valeur % Info.PasEnergie != 0)
						return;

					propositions.RemoveAll(p => p.Type == TypeProposition.Energie && p.De == de && p.A == autre);
					Ajouter(new Proposition { Type = TypeProposition.Energie, De = de, A = autre, Valeur = valeur });
					var prix = FormatDollars(PrixParMinuteDixiemes(valeur));
					Message(de, $"Offre envoyée à {autre.PlayerName} : {valeur} MW pour {prix} par minute.");
					Message(autre, $"{de.PlayerName} vous propose {valeur} MW d'énergie pour {prix} par minute.");
					Signal(autre);
					break;

				case "energie-accepter":
				{
					var p = PropositionDe(autre, de, TypeProposition.Energie);
					if (p == null)
						return;

					propositions.Remove(p);
					if (PeutCommercer(autre, de))
						CommencerContrat(autre, de, p.Valeur);
					break;
				}

				case "energie-refuser":
				{
					var p = PropositionDe(autre, de, TypeProposition.Energie);
					if (p == null)
						return;

					propositions.Remove(p);
					Message(autre, $"{de.PlayerName} refuse votre offre d'énergie.");
					break;
				}

				case "energie-annuler":
					propositions.RemoveAll(p => p.Type == TypeProposition.Energie && p.De == de && p.A == autre);
					break;

				case "energie-arreter":
					if (contrats.RemoveAll(c => (c.Vendeur == de && c.Acheteur == autre) || (c.Vendeur == autre && c.Acheteur == de)) > 0)
					{
						Message(de, $"Contrat d'énergie avec {autre.PlayerName} arrêté.");
						Message(autre, $"{de.PlayerName} arrête le contrat d'énergie.");
						MettreAJourReseau();
					}

					break;
			}
		}

		void Ajouter(Proposition p)
		{
			p.Expire = ticks + Info.DelaiProposition;
			if (p.A.IsBot)
				p.DecisionIA = ticks + Info.DelaiReponseIA;

			propositions.Add(p);
		}

		// ------------------------------------------------------------------
		// Trêves
		// ------------------------------------------------------------------
		void CommencerTreve(Player a, Player b, int minutes)
		{
			propositions.RemoveAll(p => p.Type == TypeProposition.Treve && ((p.De == a && p.A == b) || (p.De == b && p.A == a)));
			foreach (var (p, autre) in new[] { (a, b), (b, a) })
			{
				if (PeutPayerCaution(p))
					continue;

				Message(p, $"Pas de cessez-le-feu avec {autre.PlayerName} : il vous manque la caution de {Info.Caution} $.");
				Message(autre, $"Pas de cessez-le-feu : {p.PlayerName} ne peut pas verser la caution.");
				return;
			}

			var t = new Treve
			{
				J1 = a,
				J2 = b,
				Debut = ticks,
				Fin = ticks + minutes * 60 * TicksParSeconde,
				Preavis = Info.Preavis[System.Array.IndexOf(Info.Durees, minutes)],
				Caution1 = Verser(a),
				Caution2 = Verser(b),
				Zone = new ZoneTreve(world, Info, a, b),
			};
			treves.Add(t);

			a.EnemyPlayersMask = a.EnemyPlayersMask.Except(b.PlayerMask);
			b.EnemyPlayersMask = b.EnemyPlayersMask.Except(a.PlayerMask);

			ArreterHostilites(a, b);
			ActualiserProtection(a);
			ActualiserProtection(b);

			SuiviSucces.TreveSignee(a, minutes);
			SuiviSucces.TreveSignee(b, minutes);
			Message(a, $"Cessez-le-feu avec {b.PlayerName} pendant {minutes} min. Caution versée : {t.Caution1} $.");
			Message(b, $"Cessez-le-feu avec {a.PlayerName} pendant {minutes} min. Caution versée : {t.Caution2} $.");
			Signal(a);
			Signal(b);
		}

		// La caution n'est ni une dépense ni un revenu : les statistiques n'en tiennent pas compte.
		int Verser(Player p)
		{
			var r = p.PlayerActor.Trait<PlayerResources>();
			var montant = System.Math.Min(Info.Caution, r.GetCashAndResources());
			if (montant > 0 && r.TakeCash(montant))
				r.Spent -= montant;

			return montant;
		}

		static void Rendre(Player p, int montant, int gagne = 0)
		{
			if (montant + gagne <= 0 || !Actif(p))
				return;

			var r = p.PlayerActor.Trait<PlayerResources>();
			r.GiveCash(montant + gagne);
			r.Earned -= montant;
		}

		void Rompre(Treve t, Player de, Player autre)
		{
			var juste = t.CasusBelli(de, ticks);
			var delai = DelaiPour(t, de);
			t.Rupture = ticks + delai;

			var (sienne, adverse) = de == t.J1 ? (t.Caution1, t.Caution2) : (t.Caution2, t.Caution1);
			t.Caution1 = t.Caution2 = 0;
			delai /= TicksParSeconde;
			if (juste)
			{
				Rendre(de, sienne, adverse);
				ChangerReputation(autre, -Info.ReputationViolation);
				Message(de, $"Casus belli contre {autre.PlayerName} : vous gagnez sa caution ({adverse} $). Guerre dans {delai} s.");
				Message(autre, $"Casus belli ! Vos unités étaient chez {de.PlayerName} : caution perdue. Guerre dans {delai} s.");
			}
			else
			{
				t.RompuePar = de;
				Rendre(autre, adverse, sienne);
				ChangerReputation(de, -Info.ReputationTrahison);
				SuiviSucces.TreveRompue(de, autre, ticks - t.Debut);
				Message(de, $"Vous trahissez {autre.PlayerName} : caution de {sienne} $ perdue. Guerre dans {delai} s.");
				Message(autre, $"{de.PlayerName} vous trahit : vous gagnez sa caution ({sienne} $) et voyez ses unités. Guerre dans {delai} s !");
			}

			Signal(autre);
		}

		// Pendant le préavis d'une trahison, la victime voit autour de chaque unité du traître.
		void Devoiler(Treve t)
		{
			var victime = t.Autre(t.RompuePar);
			victime.Shroud.RemoveSource(t.Devoilement);
			var cases = world.ActorsWithTrait<IMove>()
				.Where(a => a.Actor.Owner == t.RompuePar && !a.Actor.IsDead && a.Actor.IsInWorld)
				.SelectMany(a => Shroud.ProjectedCellsInRange(world.Map, a.Actor.CenterPosition, WDist.Zero, WDist.FromCells(2)))
				.Distinct().ToArray();
			victime.Shroud.AddSource(t.Devoilement, Shroud.SourceType.Visibility, cases);
		}

		void SurveillerZone(Treve t)
		{
			t.Zone.Surveiller(ticks,
				(intrus, hote) =>
				{
					if (intrus.IsBot)
						return;

					Message(intrus, $"Vos unités sont chez {hote.PlayerName} : sortez-les en {Info.DelaiSortie / TicksParSeconde} s ou il aura un casus belli.");
					Signal(intrus);
				},
				(intrus, hote) =>
				{
					var nouveau = !t.CasusBelli(hote, ticks);
					if (hote == t.J1)
						t.CasusBelli1 = ticks + Info.DureeCasusBelli;
					else
						t.CasusBelli2 = ticks + Info.DureeCasusBelli;

					if (!nouveau || t.Rupture >= 0)
						return;

					Message(hote, $"Casus belli : {intrus.PlayerName} a des unités dans votre base. Vous pouvez rompre et prendre sa caution.");
					Message(intrus, $"Vos unités sont restées chez {hote.PlayerName} : il a un casus belli.");
					Signal(hote);
				});
		}

		void FinirTreve(Treve t, string raison)
		{
			treves.Remove(t);
			t.J1.Shroud.RemoveSource(t.Devoilement);
			t.J2.Shroud.RemoveSource(t.Devoilement);
			if (t.Caution1 + t.Caution2 > 0)
			{
				Rendre(t.J1, t.Caution1);
				Rendre(t.J2, t.Caution2);
				Message(t.J1, $"Votre caution de {t.Caution1} $ est rendue.");
				Message(t.J2, $"Votre caution de {t.Caution2} $ est rendue.");
			}

			t.J1.EnemyPlayersMask = t.J1.EnemyPlayersMask.Union(t.J2.PlayerMask);
			t.J2.EnemyPlayersMask = t.J2.EnemyPlayersMask.Union(t.J1.PlayerMask);
			ActualiserProtection(t.J1);
			ActualiserProtection(t.J2);

			if (raison != null)
			{
				Message(t.J1, $"{raison} avec {t.J2.PlayerName} : vous êtes de nouveau en guerre.");
				Message(t.J2, $"{raison} avec {t.J1.PlayerName} : vous êtes de nouveau en guerre.");
				Signal(t.J1);
				Signal(t.J2);
			}
		}

		static Player Proprietaire(in Target t)
		{
			if (t.Type == TargetType.Actor)
				return t.Actor.Owner;

			if (t.Type == TargetType.FrozenActor)
				return t.FrozenActor.Owner;

			return null;
		}

		// Les unités qui visaient l'autre camp (attaque, capture, infiltration...) s'arrêtent.
		void ArreterHostilites(Player a, Player b)
		{
			foreach (var actor in world.Actors.ToList())
			{
				if (actor.IsDead || !actor.IsInWorld || (actor.Owner != a && actor.Owner != b))
					continue;

				var partenaire = actor.Owner == a ? b : a;
				var vise = false;
				if (actor.CurrentActivity != null)
					foreach (var act in actor.CurrentActivity.ActivitiesImplementing<Activity>())
					{
						foreach (var t in act.GetTargets(actor))
							if (Proprietaire(t) == partenaire)
								vise = true;

						// Les activités « entrer dans » (capture, infiltration, C4...) ne déclarent leur
						// cible que par leur ligne de visée : sans ça, un ingénieur parti capturer avant
						// la trêve allait au bout et prenait le bâtiment pendant le cessez-le-feu.
						foreach (var n in act.TargetLineNodes(actor))
							if (Proprietaire(n.Target) == partenaire)
								vise = true;
					}

				foreach (var af in actor.TraitsImplementing<AttackFollow>())
					if (Proprietaire(af.RequestedTarget) == partenaire || Proprietaire(af.OpportunityTarget) == partenaire)
						vise = true;

				if (!vise)
					continue;

				foreach (var ab in actor.TraitsImplementing<AttackBase>())
					ab.OnStopOrder(actor);

				if (actor.CurrentActivity != null)
					actor.CancelActivity();
			}
		}

		void ActualiserProtection(Player p)
		{
			var actif = ATreve(p);
			foreach (var tp in world.ActorsWithTrait<ProtectionTreve>())
				if (tp.Actor.Owner == p && !tp.Actor.IsDead)
					tp.Trait.Definir(tp.Actor, actif);
		}

		// Ordre visant une unité ou un bâtiment d'un joueur en trêve avec le donneur d'ordre : refusé.
		bool IValidateOrder.OrderValidation(OrderManager orderManager, World world, int clientId, Order order)
		{
			if (order.Subject == null || treves.Count == 0)
				return true;

			var cible = Proprietaire(order.Target);
			var sujet = order.Subject.Owner;
			if (cible == null && order.Target.Type == TargetType.Terrain)
				return ZoneAutorisee(order, sujet);

			if (cible == null || cible == sujet || !EnTreve(sujet, cible))
				return true;

			Message(sujet, $"Cessez-le-feu avec {cible.PlayerName} : ordre refusé.");
			return false;
		}

		// Déplacement, tir au sol, construction ou pouvoir spécial visant la zone de l'autre : refusé.
		bool ZoneAutorisee(Order order, Player sujet)
		{
			if (order.OrderString == "PlaceBeacon" || order.OrderString == "SetRallyPoint"
				|| order.Subject.Info.HasTraitInfo<HarvesterInfo>())
				return true;

			var c = world.Map.CellContaining(order.Target.CenterPosition);
			foreach (var t in treves)
			{
				if ((t.J1 != sujet && t.J2 != sujet) || !t.Zone.Contient(t.Autre(sujet), c))
					continue;

				// Un ordre groupé arrive unité par unité : un seul message.
				if (!dernierRefus.TryGetValue(sujet, out var dernier) || ticks - dernier >= TicksParSeconde)
				{
					dernierRefus[sujet] = ticks;
					Message(sujet, $"Cessez-le-feu : la base de {t.Autre(sujet).PlayerName} est une zone interdite.");
				}

				return false;
			}

			return true;
		}

		bool IRenderAnnotations.SpatiallyPartitionable => false;

		IEnumerable<IRenderable> IRenderAnnotations.RenderAnnotations(Actor self, WorldRenderer wr)
		{
			var local = world.LocalPlayer;
			if (local == null)
				yield break;

			// Seulement sur le terrain exploré : le contour ne doit pas révéler une base inconnue.
			foreach (var t in treves)
				foreach (var (a, b, c) in t.Zone.Bords)
					if (local.Shroud.IsExplored(c))
						yield return new LineAnnotationRenderable(a, b, 1, Color.FromArgb(160, 255, 90, 60));
		}

		// ------------------------------------------------------------------
		// Énergie
		// ------------------------------------------------------------------
		void CommencerContrat(Player vendeur, Player acheteur, int mw)
		{
			contrats.RemoveAll(c => c.Vendeur == vendeur && c.Acheteur == acheteur);
			contrats.Add(new ContratEnergie { Vendeur = vendeur, Acheteur = acheteur, MW = mw });
			var prix = FormatDollars(PrixParMinuteDixiemes(mw));
			Message(vendeur, $"Contrat signé : vous vendez {mw} MW à {acheteur.PlayerName} pour {prix} par minute.");
			Message(acheteur, $"Contrat signé : vous achetez {mw} MW à {vendeur.PlayerName} pour {prix} par minute.");
			MettreAJourReseau();
		}

		void MettreAJourReseau()
		{
			var transfos = world.ActorsWithTrait<Transformateur>()
				.Where(t => !t.Actor.IsDead && t.Actor.IsInWorld && !t.Trait.IsTraitDisabled)
				.OrderBy(t => t.Actor.ActorID).ToList();
			var composantes = ReseauElectrique.Composantes(world, transfos.Select(t => t.Actor));

			var flux = new Dictionary<Actor, int>();
			foreach (var t in transfos)
				flux[t.Actor] = 0;

			foreach (var c in contrats)
			{
				c.Relie = false;
				foreach (var v in transfos.Where(t => t.Actor.Owner == c.Vendeur))
				{
					var b = transfos.FirstOrDefault(t => t.Actor.Owner == c.Acheteur && composantes[t.Actor] == composantes[v.Actor]);
					if (b.Actor == null)
						continue;

					c.Relie = true;
					flux[v.Actor] -= c.MW;
					flux[b.Actor] += c.MW;
					break;
				}
			}

			foreach (var t in transfos)
				t.Trait.DefinirFlux(t.Actor, flux[t.Actor]);
		}

		void Payer()
		{
			foreach (var c in contrats.ToList())
			{
				if (!c.Relie)
					continue;

				// Prix par seconde : MW × Prix / 10 / 60 $ ; on compte en 600es de dollar.
				c.Reste += c.MW * Info.Prix;
				var montant = c.Reste / 600;
				c.Reste %= 600;
				if (montant <= 0)
					continue;

				var achat = c.Acheteur.PlayerActor.Trait<PlayerResources>();
				if (!achat.TakeCash(montant))
				{
					contrats.Remove(c);
					Message(c.Acheteur, $"Fonds insuffisants : contrat d'énergie avec {c.Vendeur.PlayerName} arrêté.");
					Message(c.Vendeur, $"{c.Acheteur.PlayerName} ne peut plus payer : contrat d'énergie arrêté.");
					continue;
				}

				c.Vendeur.PlayerActor.Trait<PlayerResources>().GiveCash(montant);
				SuiviSucces.Signaler(c.Vendeur, "energie.vendue", montant);
				if (!Allies(c.Vendeur, c.Acheteur))
					SuiviSucces.Signaler(c.Vendeur, "energie.vendue.ennemi", montant);
			}
		}

		// ------------------------------------------------------------------
		// IA
		// ------------------------------------------------------------------
		static int Armee(Player p)
		{
			return p.PlayerActor.TraitOrDefault<PlayerStatistics>()?.ArmyValue ?? 0;
		}

		void DecisionIA(Proposition p)
		{
			p.DecisionIA = -1;
			var accepte = false;
			if (p.Type == TypeProposition.Treve)
				{
				var reputation = Reputation(p.De);
				accepte = reputation > Info.ReputationRefusIA
					&& (long)Armee(p.A) * 10000 <= (long)Armee(p.De) * Info.SeuilArmeeIA * reputation;
				if (!accepte && reputation < 100)
					Message(p.De, $"{p.A.PlayerName} se méfie de vous (réputation : {reputation}/100).");
			}

			// L'IA ne construit pas de transformateur : elle refuse l'énergie.
			Resoudre(p.A, Ordre(p.A, p.De, (p.Type == TypeProposition.Treve ? "treve-" : "energie-") + (accepte ? "accepter" : "refuser")));
		}

		void ITick.Tick(Actor self)
		{
			ticks++;

			foreach (var p in propositions.ToList())
			{
				if (!propositions.Contains(p))
					continue;

				if (!Actif(p.De) || !Actif(p.A))
					propositions.Remove(p);
				else if (ticks >= p.Expire)
				{
					propositions.Remove(p);
					Message(p.De, $"{p.A.PlayerName} n'a pas répondu : proposition expirée.");
				}
				else if (p.DecisionIA >= 0 && ticks >= p.DecisionIA)
					DecisionIA(p);
			}

			foreach (var t in treves.ToList())
			{
				if (!Actif(t.J1) || !Actif(t.J2))
					FinirTreve(t, null);
				else if (t.Rupture >= 0 && ticks >= t.Rupture)
				{
					FinirTreve(t, "Cessez-le-feu rompu");
					if (t.RompuePar != null)
						SuiviSucces.GuerreReprise(t.RompuePar, t.Autre(t.RompuePar));
				}
				else if (ticks >= t.Fin)
				{
					FinirTreve(t, "Fin du cessez-le-feu");
					if (t.Rupture < 0)
					{
						ChangerReputation(t.J1, Info.ReputationTenue);
						ChangerReputation(t.J2, Info.ReputationTenue);
						SuiviSucces.Signaler(t.J1, "treves.tenues");
						SuiviSucces.Signaler(t.J2, "treves.tenues");
					}
				}
				else
				{
					if (ticks % (2 * TicksParSeconde) == 0)
						t.Zone.Calculer();

					if (ticks % 5 == 0)
						SurveillerZone(t);

					if (t.RompuePar != null && ticks % 10 == 0)
						Devoiler(t);

					if (ticks % TicksParSeconde != 0)
						continue;

					// Filet chaque seconde : une cible cachée dans le brouillard au début de la trêve,
					// ou une unité sortie d'un transport, ne doit pas pouvoir agir contre l'autre camp.
					ArreterHostilites(t.J1, t.J2);
				}
			}

			if (ticks % TicksParSeconde != 0)
				return;

			foreach (var c in contrats.ToList())
			{
				if (PeutCommercer(c.Vendeur, c.Acheteur))
					continue;

				contrats.Remove(c);
				Message(c.Vendeur, $"Contrat d'énergie avec {c.Acheteur.PlayerName} arrêté (ni allié ni en trêve).");
				Message(c.Acheteur, $"Contrat d'énergie avec {c.Vendeur.PlayerName} arrêté (ni allié ni en trêve).");
			}

			MettreAJourReseau();
			Payer();
		}
	}

	[TraitLocation(SystemActors.Player)]
	[Desc("Lets the player use the diplomacy orders (" + nameof(Diplomatie) + ").")]
	public class OrdresDiplomatieInfo : TraitInfo<OrdresDiplomatie> { }

	public class OrdresDiplomatie : IResolveOrder
	{
		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString == Diplomatie.OrderName)
				self.World.WorldActor.TraitOrDefault<Diplomatie>()?.Resoudre(self.Owner, order);
		}
	}

	[Desc("Grants a condition while the owner is in a ceasefire (used to make infantry uncrushable).")]
	public class ProtectionTreveInfo : TraitInfo
	{
		[GrantedConditionReference]
		[FieldLoader.Require]
		public readonly string Condition = null;

		// Déclarée aussi consommée : la vérification des règles ne signale pas les unités qui
		// n'ont pas de Crushable (Tanya, Karnthal, civils...) et ignorent donc la condition.
		[ConsumedConditionReference]
		public IEnumerable<string> ConditionVerifiee => new[] { Condition };

		public override object Create(ActorInitializer init) { return new ProtectionTreve(this); }
	}

	public class ProtectionTreve : INotifyCreated, INotifyOwnerChanged
	{
		readonly ProtectionTreveInfo info;
		int token = Actor.InvalidConditionToken;

		public ProtectionTreve(ProtectionTreveInfo info) { this.info = info; }

		public void Definir(Actor self, bool actif)
		{
			if (actif && token == Actor.InvalidConditionToken)
				token = self.GrantCondition(info.Condition);
			else if (!actif && token != Actor.InvalidConditionToken)
				token = self.RevokeCondition(token);
		}

		void Actualiser(Actor self)
		{
			var d = self.World.WorldActor.TraitOrDefault<Diplomatie>();
			Definir(self, d != null && d.ATreve(self.Owner));
		}

		void INotifyCreated.Created(Actor self) { Actualiser(self); }

		void INotifyOwnerChanged.OnOwnerChanged(Actor self, Player oldOwner, Player newOwner) { Actualiser(self); }
	}
}
