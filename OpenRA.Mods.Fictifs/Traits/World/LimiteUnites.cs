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
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Option de partie « Limite de 100 unités » : les usines ne livrent plus rien à un joueur
	// (humain ou IA) qui a déjà 100 unités. L'unité prête attend dans la file et sort dès qu'une place se libère.
	// Comptent : tout ce qui se produit dans une file d'unités, y compris à bord d'un transport.
	// Ne comptent pas : bâtiments, collecteurs et drones lancés par un porte-drones. Les unités obtenues
	// autrement (caisses, capture, renforts) comptent mais ne sont jamais refusées.
	// Les voitures motrices d'un train blindé (RailCar.Motorise) comptent pour une seule unité tant qu'elles
	// sont attelées ensemble, et pour une chacune une fois dételées.

	[TraitLocation(SystemActors.World)]
	[Desc("Lobby checkbox limiting how many units each player can own through production.")]
	public class LimiteUnitesInfo : TraitInfo, ILobbyOptions
	{
		public const string OptionId = "unitlimit";

		[Desc("Units per player when the option is enabled.")]
		public readonly int Limite = 100;

		[Desc("Buildable queues whose actors count as units.")]
		public readonly HashSet<string> Files = new() { "Infantry", "Vehicle", "Aircraft", "Ship", "Train" };

		public readonly bool Default = false;
		public readonly bool Locked = false;
		public readonly int DisplayOrder = 8;

		IEnumerable<LobbyOption> ILobbyOptions.LobbyOptions(MapPreview map)
		{
			yield return new LobbyBooleanOption(map, OptionId, $"Limite de {Limite} unités",
				$"Chaque joueur, IA comprises, est limité à {Limite} unités.\nLes bâtiments et les collecteurs ne comptent pas.",
				true, DisplayOrder, Default, Locked);
		}

		public override object Create(ActorInitializer init) { return new LimiteUnites(init.World, this); }
	}

	public class LimiteUnites : ITick
	{
		// Délai entre deux rappels à l'écran (30 s).
		const int DelaiRappel = 750;

		public readonly LimiteUnitesInfo Info;
		public readonly bool Active;

		// Recompté au début de chaque tick (même moment sur tous les PC), puis augmenté à chaque unité livrée :
		// deux usines qui finissent au même tick ne dépassent pas la limite.
		readonly Dictionary<Player, int> unites = new();
		readonly Dictionary<ActorInfo, bool> compte = new();
		int prochainRappel;

		public LimiteUnites(World world, LimiteUnitesInfo info)
		{
			Info = info;
			Active = world.LobbyInfo.GlobalSettings.OptionOrDefault(LimiteUnitesInfo.OptionId, info.Default);
		}

		public bool Compte(ActorInfo actor)
		{
			if (!compte.TryGetValue(actor, out var resultat))
			{
				var buildable = actor.TraitInfoOrDefault<BuildableInfo>();
				resultat = buildable != null && !actor.HasTraitInfo<BuildingInfo>() && !actor.HasTraitInfo<HarvesterInfo>()
					&& buildable.Queue.Overlaps(Info.Files);
				compte.Add(actor, resultat);
			}

			return resultat;
		}

		void ITick.Tick(Actor self)
		{
			if (!Active)
				return;

			unites.Clear();
			foreach (var a in self.World.ActorsHavingTrait<Buildable>())
				if (!a.IsDead && Compte(a.Info) && a.Info.TraitInfoOrDefault<RailCarInfo>()?.Motorise != true)
					unites[a.Owner] = Unites(a.Owner) + 1;

			foreach (var t in self.World.ActorsWithTrait<RailCar>())
				if (t.Trait.Info.Motorise && !t.Actor.IsDead
					&& (t.Trait.Train == null || t.Trait.Train.Cars.First(c => c.Info.Motorise) == t.Trait))
					unites[t.Actor.Owner] = Unites(t.Actor.Owner) + 1;
		}

		/// <summary>La limite si l'option est cochée, sinon null (pour les IA, qui adaptent alors leur jeu).</summary>
		public static LimiteUnites Pour(World world)
		{
			var limite = world.WorldActor.TraitOrDefault<LimiteUnites>();
			return limite != null && limite.Active ? limite : null;
		}

		public int Unites(Player player) { return unites.TryGetValue(player, out var n) ? n : 0; }

		public bool PeutLivrer(Player player, ActorInfo unit)
		{
			if (!Active || !Compte(unit) || Unites(player) < Info.Limite)
				return true;

			// Affichage seulement : sans effet sur la partie.
			if (player == player.World.LocalPlayer && player.World.WorldTick >= prochainRappel)
			{
				prochainRappel = player.World.WorldTick + DelaiRappel;
				TextNotificationsManager.AddTransientLine($"Limite de {Info.Limite} unités atteinte.", player);
			}

			return false;
		}

		public void Livree(Player player, ActorInfo unit)
		{
			if (Active && Compte(unit))
				unites[player] = Unites(player) + 1;
		}
	}
}
