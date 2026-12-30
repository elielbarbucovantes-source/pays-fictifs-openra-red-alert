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
using OpenRA.Network;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Records à battre (mods/fictifs/records.yaml) : compare chaque joueur humain à la partie de référence.
	//
	// Ne fait qu'observer des statistiques identiques sur tous les PC : aucun ordre, rien de synchronisé.
	// Les entrées passent par Observer, qui avale les erreurs : une exception chez un seul joueur
	// arrêterait sa partie.
	[TraitLocation(SystemActors.World)]
	[Desc("Compares human players with the records shipped in mods/fictifs/records.yaml.")]
	public class RecordsPartieInfo : TraitInfo
	{
		[Desc("Ticks between two comparisons with the record game.")]
		public readonly int Palier = 15000;

		public override object Create(ActorInitializer init) { return new RecordsPartie(init.Self, this); }
	}

	public class RecordsPartie : ITick, IWorldLoaded, IValidateOrder, IGameOver, INotifyPlayerDisconnected, INotifyActorDisposing
	{
		static readonly Dictionary<string, Func<PlayerStatistics, PlayerResources, long>> Mesures = new()
		{
			{ "valeur-detruite", (s, r) => s.KillsCost },
			{ "unites-detruites", (s, r) => s.UnitsKilled },
			{ "batiments-detruits", (s, r) => s.BuildingsKilled },
			{ "argent-gagne", (s, r) => r.Earned },
			{ "armee-max", (s, r) => s.ArmyValue },
			{ "points", (s, r) => s.Experience },
		};

		readonly RecordsPartieInfo info;
		readonly World world;

		// Meilleures valeurs de la partie, par joueur encore en jeu.
		readonly Dictionary<Player, Dictionary<string, long>> enJeu = new();
		readonly HashSet<string> annonces = new();

		// Le moteur compte les virements reçus comme de l'argent gagné : à retirer, sinon deux alliés
		// battraient le record en se renvoyant la même somme.
		readonly Dictionary<Player, long> recus = new();
		bool actif;

		public RecordsPartie(Actor self, RecordsPartieInfo info)
		{
			this.info = info;
			world = self.World;
		}

		public static void VirementRecu(Player joueur, int montant)
		{
			var t = joueur.World.WorldActor.TraitOrDefault<RecordsPartie>();
			if (t != null)
				t.recus[joueur] = t.recus.GetValueOrDefault(joueur) + montant;
		}

		void Observer(Action action)
		{
			if (!actif)
				return;

			try
			{
				action();
			}
			catch (Exception e)
			{
				actif = false;
				Log.Write("debug", $"Records : suivi arrêté pour cette partie : {e}");
			}
		}

		void IWorldLoaded.WorldLoaded(World w, OpenRA.Graphics.WorldRenderer wr)
		{
			if (w.Type != WorldType.Regular || w.IsReplay || w.Map.Visibility.HasFlag(MapVisibility.MissionSelector))
				return;

			var joueurs = w.Players.Where(p => p.Playable && !p.NonCombatant && !p.Spectating).ToArray();
			foreach (var p in joueurs.Where(p => !p.IsBot && joueurs.Any(q => !p.IsAlliedWith(q))))
				enJeu[p] = new Dictionary<string, long>();

			actif = enJeu.Count > 0;
		}

		void ITick.Tick(Actor self)
		{
			if (!actif)
				return;

			Observer(() =>
			{
				foreach (var p in enJeu.Keys.Where(p => p.WinState != WinState.Undefined).ToArray())
					Terminer(p);

				if (world.WorldTick % 25 != 0)
					return;

				foreach (var p in enJeu.Keys)
					Relever(p);

				if (world.WorldTick % info.Palier == 0)
					Comparer(world.WorldTick / info.Palier);
			});
		}

		void Relever(Player p)
		{
			var stats = p.PlayerActor.Trait<PlayerStatistics>();
			var ressources = p.PlayerActor.Trait<PlayerResources>();
			var valeurs = enJeu[p];
			foreach (var r in StockRecords.Tous)
			{
				if (!Mesures.TryGetValue(r.Id, out var mesure))
					continue;

				var v = mesure(stats, ressources);
				if (r.Id == "argent-gagne")
					v -= recus.GetValueOrDefault(p);

				if (valeurs.TryGetValue(r.Id, out var avant) && avant >= v)
					continue;

				valeurs[r.Id] = v;
				if (p != world.LocalPlayer || v <= StockRecords.ABattre(r).Valeur || !annonces.Add(r.Id) || world.IsLoadingGameSave)
					continue;

				var ancien = StockRecords.ABattre(r);
				TextNotificationsManager.AddSystemLine("Record", $"{r.Titre} : vous battez {ancien.Joueur} ({StockRecords.Texte(r, ancien.Valeur)}) !");
				StockSucces.Annonces.Enqueue(new Annonce("Record battu", r.Titre, $"Ancien record : {StockRecords.Texte(r, ancien.Valeur)} ({ancien.Joueur})"));
			}
		}

		// Toutes les 10 minutes : où en est le joueur par rapport à la partie du record au même moment.
		void Comparer(int palier)
		{
			var moi = world.LocalPlayer;
			if (moi == null || world.IsLoadingGameSave || !enJeu.TryGetValue(moi, out var valeurs))
				return;

			var lignes = StockRecords.Tous.Where(r => r.Paliers.Length >= palier && valeurs.ContainsKey(r.Id)).ToArray();
			if (lignes.Length == 0)
				return;

			var devant = lignes.Count(r => valeurs[r.Id] >= r.Paliers[palier - 1]);
			var premier = lignes[0];
			TextNotificationsManager.AddSystemLine("Record",
				$"À {palier * info.Palier / 1500} min, vous êtes devant la partie record sur {devant} critère(s) sur {lignes.Length}. " +
				$"{premier.Titre} : {StockRecords.Texte(premier, valeurs[premier.Id])}, contre {StockRecords.Texte(premier, premier.Paliers[palier - 1])} pour {premier.Joueur}.");
		}

		void Terminer(Player p)
		{
			if (!enJeu.ContainsKey(p))
				return;

			Relever(p);
			enJeu.Remove(p, out var valeurs);
			var battu = false;
			foreach (var r in StockRecords.Tous)
				if (valeurs.TryGetValue(r.Id, out var v))
					battu |= StockRecords.Noter(r, v, p.PlayerName, world.Map.Title, p == world.LocalPlayer);

			if (battu || p == world.LocalPlayer)
				StockRecords.Sauver();
		}

		void ToutTerminer()
		{
			Observer(() =>
			{
				foreach (var p in enJeu.Keys.ToArray())
					Terminer(p);
			});
		}

		// Une désynchronisation termine aussi la partie, mais n'est signalée qu'après : elle ne compte pas.
		void IGameOver.GameOver(World w)
		{
			Game.RunAfterTick(() =>
			{
				if (ReprisePartie.EstDesynchronisee(w))
					actif = false;
				else
					ToutTerminer();
			});
		}

		// Une IA prend le relais : ce qu'elle fera n'est plus à mettre au compte du joueur.
		void INotifyPlayerDisconnected.PlayerDisconnected(Actor self, Player p) { Observer(() => Terminer(p)); }

		// Partie quittée avant la fin.
		void INotifyActorDisposing.Disposing(Actor self)
		{
			if (!world.IsLoadingGameSave && !ReprisePartie.EstDesynchronisee(world))
				ToutTerminer();
		}

		// Menu debug utilisé, par n'importe quel joueur : la partie ne compte plus pour les records.
		bool IValidateOrder.OrderValidation(OrderManager orderManager, World w, int clientId, Order order)
		{
			if (actif && order.OrderString != null && order.OrderString.StartsWith("Dev", StringComparison.Ordinal)
				&& order.Subject?.Owner?.PlayerActor.TraitOrDefault<DeveloperMode>()?.Enabled == true)
				actif = false;

			return true;
		}
	}
}
