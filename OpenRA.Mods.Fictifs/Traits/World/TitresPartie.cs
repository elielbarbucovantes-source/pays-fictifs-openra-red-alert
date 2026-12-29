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
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Fictifs.Succes;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Titres décernés pendant la partie (« Je te carry, mec »...). Chacun va au meilleur du moment
	// et change de main quand un autre le dépasse nettement.
	//
	// Chaque client les calcule seul, à partir de statistiques identiques partout : aucun ordre,
	// aucun effet sur la partie. Les titres d'équipe (points, argent, armée) ne sont montrés qu'à
	// l'équipe concernée, pour ne rien apprendre à l'adversaire.
	//
	// Les titres du joueur de ce PC sont comptés avec les succès (compteurs « titre:ID », voir
	// SuiviSucces) et rangés dans la catégorie « Titres » de l'écran des succès. Les identifiants
	// sont sauvegardés : ne pas les changer.
	[TraitLocation(SystemActors.World)]
	[Desc("Awards fun titles to players during a game.")]
	public class TitresPartieInfo : TraitInfo
	{
		[Desc("No title is awarded before this many ticks.")]
		public readonly int Debut = 4500;

		[Desc("Ticks between two rounds.")]
		public readonly int Intervalle = 750;

		[Desc("Most titles announced to one player per round.")]
		public readonly int MaxParTour = 2;

		[Desc("A title does not change hands again before this many ticks.")]
		public readonly int Duree = 3000;

		[Desc("A challenger needs this percentage of the holder's (or runner-up's) value.")]
		public readonly int Avance = 110;

		public override object Create(ActorInitializer init) { return new TitresPartie(init.Self, this); }
	}

	public class TitresPartie : ITick, IWorldLoaded, IGameOver
	{
		public sealed class Titre
		{
			public readonly string Id;
			public readonly string Nom;
			public readonly string Raison;
			public readonly bool Equipe;
			public readonly long Minimum;
			public readonly Func<TitresPartie, Player, long> Mesure;

			public Titre(string id, string nom, string raison, bool equipe, long minimum, Func<TitresPartie, Player, long> mesure)
			{
				Id = id;
				Nom = nom;
				Raison = raison;
				Equipe = equipe;
				Minimum = minimum;
				Mesure = mesure;
			}

			public string Compteur => "titre:" + Id;
		}

		sealed class Attribution
		{
			public Titre Titre;
			public Player[] Groupe;
			public Player Tenant;
			public int Depuis = int.MinValue / 2;
		}

		readonly TitresPartieInfo info;
		readonly World world;
		readonly List<Attribution> attributions = new();
		readonly Dictionary<Player, long> virements = new();
		readonly Dictionary<Player, Player[]> equipes = new();
		bool termine = true;

		public TitresPartie(Actor self, TitresPartieInfo info)
		{
			this.info = info;
			world = self.World;
		}

		static PlayerStatistics S(Player p) { return p.PlayerActor.Trait<PlayerStatistics>(); }

		static PlayerResources R(Player p) { return p.PlayerActor.Trait<PlayerResources>(); }

		long MeilleurScore(Player p) { return equipes[p].Max(e => S(e).Experience); }

		public static readonly Titre[] Titres =
		{
			// Équipe
			new Titre("carry", "Je te carry, mec", "le plus de points de l'équipe", true, 100, (t, p) => S(p).Experience),
			new Titre("sac-a-dos", "Sac à dos", "deux fois moins de points que le meilleur de l'équipe", true, 100,
				(t, p) => 2 * S(p).Experience < t.MeilleurScore(p) ? t.MeilleurScore(p) - S(p).Experience : 0),
			new Titre("banque", "La Banque de Maman", "le plus d'argent envoyé aux alliés", true, 1000,
				(t, p) => t.virements.TryGetValue(p, out var v) ? v : 0),
			new Titre("picsou", "Picsou", "la plus grosse caisse de l'équipe, et il ne partage pas", true, 10000,
				(t, p) => R(p).GetCashAndResources()),
			new Titre("papa", "C'est qui le papa ?", "la plus grosse armée de l'équipe", true, 8000, (t, p) => S(p).ArmyValue),
			new Titre("cac40", "Le vrai patron du CAC 40", "le plus d'argent gagné de l'équipe", true, 15000, (t, p) => R(p).Earned),

			// Tout le monde
			new Titre("rambo", "Sors de ce corps, Rambo", "le plus d'unités détruites", false, 25, (t, p) => S(p).UnitsKilled),
			new Titre("demolir", "Permis de démolir", "le plus de bâtiments détruits", false, 5, (t, p) => S(p).BuildingsKilled),
			new Titre("chair-a-canon", "Chair à canon premium", "le plus d'unités perdues", false, 30, (t, p) => S(p).UnitsDead),
			new Titre("expulse", "Expulsé sans préavis", "le plus de bâtiments perdus", false, 5, (t, p) => S(p).BuildingsDead),
			new Titre("qualite-prix", "Rapport qualité-prix", "détruit au moins 3 fois plus cher qu'il ne perd", false, 300,
				(t, p) => S(p).KillsCost < 5000 ? 0 : S(p).KillsCost * 100L / Math.Max(1000, S(p).DeathsCost)),
			new Titre("doigts-en-feu", "Doigts en feu", "le plus d'ordres donnés", false, 600, (t, p) => p.IsBot ? 0 : S(p).OrderCount),
			new Titre("touriste", "Touriste", "le seul à n'avoir rien détruit après 10 minutes", false, 1,
				(t, p) => t.world.WorldTick >= 15000 && S(p).UnitsKilled + S(p).BuildingsKilled == 0 ? 1 : 0),
			new Titre("couteau", "Couteau dans le dos", "la pire réputation après ses trahisons", false, 25,
				(t, p) => 100 - (t.world.WorldActor.TraitOrDefault<Diplomatie>()?.Reputation(p) ?? 100)),
		};

		void IWorldLoaded.WorldLoaded(World w, OpenRA.Graphics.WorldRenderer wr)
		{
			if (w.Type != WorldType.Regular || w.Map.Visibility.HasFlag(MapVisibility.MissionSelector))
				return;

			// Équipes fixées au début : à la fin, le moteur donne tout le monde pour allié.
			var joueurs = w.Players.Where(p => !p.NonCombatant && !p.Spectating && (p.Playable || p.IsBot)).ToArray();
			foreach (var p in joueurs)
				equipes[p] = joueurs.Where(q => q == p || (p.IsAlliedWith(q) && q.IsAlliedWith(p))).ToArray();

			foreach (var t in Titres)
			{
				var groupes = t.Equipe ? joueurs.Where(p => equipes[p][0] == p).Select(p => equipes[p]) : new[] { joueurs };
				foreach (var g in groupes.Where(g => g.Length > 1))
					attributions.Add(new Attribution { Titre = t, Groupe = g });
			}

			termine = false;
		}

		public static void Virement(Player de, int montant)
		{
			var t = de.World.WorldActor.TraitOrDefault<TitresPartie>();
			if (t != null)
				t.virements[de] = (t.virements.TryGetValue(de, out var v) ? v : 0) + montant;
		}

		static bool EnJeu(Player p) { return p.WinState != WinState.Lost && !p.PlayerActor.Disposed; }

		bool Visible(Attribution a)
		{
			var local = world.LocalPlayer;
			return !a.Titre.Equipe || local == null || local.Spectating || a.Groupe.Contains(local);
		}

		void ITick.Tick(Actor self)
		{
			if (termine)
				return;

			if (world.LocalPlayer != null && world.LocalPlayer.WinState != WinState.Undefined)
				Bilan();
			else if (world.WorldTick >= info.Debut && world.WorldTick % info.Intervalle == 0)
				Decerner();
		}

		void IGameOver.GameOver(World w) { Bilan(); }

		void Decerner()
		{
			var annonces = 0;
			foreach (var a in attributions)
			{
				// Un éliminé rend son titre.
				if (a.Tenant != null && !EnJeu(a.Tenant))
					a.Tenant = null;

				if (annonces >= info.MaxParTour || world.WorldTick - a.Depuis < info.Duree)
					continue;

				var classes = a.Groupe.Where(EnJeu).Select(p => (Joueur: p, Valeur: a.Titre.Mesure(this, p)))
					.OrderByDescending(c => c.Valeur).ToArray();
				if (classes.Length == 0 || classes[0].Valeur < a.Titre.Minimum)
				{
					a.Tenant = null;
					continue;
				}

				// Il faut devancer nettement le suivant : pas de titre qui saute à chaque tour.
				var premier = classes[0];
				if (premier.Joueur == a.Tenant || (classes.Length > 1 && premier.Valeur * 100 < classes[1].Valeur * info.Avance))
					continue;

				a.Tenant = premier.Joueur;
				a.Depuis = world.WorldTick;
				if (!Visible(a))
					continue;

				annonces++;
				Annoncer(a);
			}
		}

		void Annoncer(Attribution a)
		{
			// Compté même pendant le rejeu d'une sauvegarde : les compteurs de la partie sont remplacés, pas ajoutés.
			SuiviSucces.Signaler(a.Tenant, a.Titre.Compteur);

			// Une partie rechargée est rejouée depuis le début : pas d'annonces en rafale.
			if (world.IsLoadingGameSave)
				return;

			TextNotificationsManager.AddSystemLine("Titre", $"{a.Tenant.PlayerName} : « {a.Titre.Nom} » ({a.Titre.Raison})");
			if (a.Tenant == world.LocalPlayer)
				StockSucces.Annonces.Enqueue(new Annonce("Vous décrochez un titre", a.Titre.Nom, a.Titre.Raison));
		}

		void Bilan()
		{
			if (termine)
				return;

			termine = true;
			foreach (var g in attributions.Where(a => a.Tenant != null && Visible(a)).GroupBy(a => a.Tenant))
				TextNotificationsManager.AddSystemLine("Palmarès", $"{g.Key.PlayerName} : {string.Join(", ", g.Select(a => $"« {a.Titre.Nom} »"))}");
		}
	}
}
