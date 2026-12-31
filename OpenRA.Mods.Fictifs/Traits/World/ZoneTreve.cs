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
using System.Runtime.CompilerServices;
using OpenRA.Mods.Cnc.Traits;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Zone interdite d'une trêve (Diplomatie.cs) : les cases proches des bâtiments de l'autre camp.
	//
	// Une case disputée appartient au bâtiment le plus proche : deux bases voisines restent
	// utilisables. Une unité qui entre est renvoyée à la dernière case qu'elle occupait dehors.
	// Celles qui étaient déjà dedans (signature, débarquement) ont un délai pour sortir, puis
	// donnent un casus belli. Une unité rattrapée par une base qui s'agrandit est tolérée : sinon,
	// il suffirait de construire à côté d'une armée pour salir sa réputation. Les collecteurs et les avions qui ne
	// savent pas s'arrêter en vol sont libres ; les unités des IA rentrent toutes seules.
	//
	// Entrent aussi librement (et y agissent, voir Diplomatie) : les unités d'espionnage ou sans arme
	// des joueurs humains (Libre), et les appareils envoyés par un pouvoir spécial (DePouvoir).
	public class ZoneTreve
	{
		sealed class Suivi
		{
			public CPos? Dehors;
			public int Entree = -1;
			public bool Toleree;
			public int Renvoi = int.MinValue / 2;
		}

		readonly World world;
		readonly DiplomatieInfo info;
		readonly Player j1, j2;
		readonly CellLayer<int> d1, d2;
		readonly Dictionary<Actor, Suivi> suivis = new();

		public readonly List<(WPos A, WPos B, CPos Case)> Bords = new();

		public ZoneTreve(World world, DiplomatieInfo info, Player j1, Player j2)
		{
			this.world = world;
			this.info = info;
			this.j1 = j1;
			this.j2 = j2;
			d1 = new CellLayer<int>(world.Map);
			d2 = new CellLayer<int>(world.Map);
			Calculer();
		}

		/// <summary>La case est-elle dans la zone de ce joueur, interdite à l'autre ?</summary>
		public bool Contient(Player proprietaire, CPos c)
		{
			var (sienne, autre) = proprietaire == j1 ? (d1, d2) : (d2, d1);
			return sienne.Contains(c) && sienne[c] != int.MaxValue && sienne[c] < autre[c];
		}

		// PERF: la zone ne dépend que de l'emplacement et du camp de ces bâtiments.
		List<(CPos Centre, bool Premier)> batiments;

		public void Calculer()
		{
			var actuels = new List<(CPos Centre, bool Premier)>();

			// Une ambassade n'a pas de zone : bâtie chez l'autre, elle lui interdirait sa propre base.
			foreach (var b in world.ActorsHavingTrait<Building>())
			{
				if (b.IsDead || !b.IsInWorld || (b.Owner != j1 && b.Owner != j2) || b.Info.HasTraitInfo<LineBuildInfo>()
					|| b.Info.HasTraitInfo<AmbassadeInfo>())
					continue;

				actuels.Add((world.Map.CellContaining(b.CenterPosition), b.Owner == j1));
			}

			if (batiments != null && batiments.SequenceEqual(actuels))
				return;

			batiments = actuels;
			d1.Clear(int.MaxValue);
			d2.Clear(int.MaxValue);
			var r = info.RayonZone;
			foreach (var (centre, premier) in actuels)
			{
				var couche = premier ? d1 : d2;
				for (var y = -r; y <= r; y++)
				{
					for (var x = -r; x <= r; x++)
					{
						var d = x * x + y * y;
						var c = centre + new CVec(x, y);
						if (d <= r * r && couche.Contains(c) && d < couche[c])
							couche[c] = d;
					}
				}
			}

			// Contour dessiné chez le joueur local : affichage seulement.
			Bords.Clear();
			var local = world.LocalPlayer;
			if (local != j1 && local != j2)
				return;

			var hote = local == j1 ? j2 : j1;
			foreach (var c in world.Map.AllCells)
			{
				if (!Contient(hote, c))
					continue;

				var p = world.Map.CenterOfCell(c);
				void Bord(int dx, int dy, WVec a, WVec b)
				{
					if (!Contient(hote, c + new CVec(dx, dy)))
						Bords.Add((p + a, p + b, c));
				}

				Bord(0, -1, new WVec(-512, -512, 0), new WVec(512, -512, 0));
				Bord(0, 1, new WVec(-512, 512, 0), new WVec(512, 512, 0));
				Bord(-1, 0, new WVec(-512, -512, 0), new WVec(-512, 512, 0));
				Bord(1, 0, new WVec(512, -512, 0), new WVec(512, 512, 0));
			}
		}

		/// <summary>
		/// Unité d'espionnage ou sans arme : la zone et les cibles de l'autre lui restent permises pendant
		/// une trêve. Pas les transporteurs, ni ce qui fait des dégâts sans avoir d'arme (mines, MAD, drones).
		/// Les IA n'ont pas cette liberté : leurs ingénieurs captureraient tout pendant la paix.
		/// </summary>
		public static bool Libre(Actor a)
		{
			return !a.Owner.IsBot && LibreParType(a.Info);
		}

		// PERF: ne dépend que du type de l'unité.
		static readonly ConditionalWeakTable<ActorInfo, object> Libres = new();
		static bool LibreParType(ActorInfo type) { return (bool)Libres.GetValue(type, i => CalculerLibre(i)); }

		static bool CalculerLibre(ActorInfo i)
		{
			if (!i.HasTraitInfo<IMoveInfo>() || i.HasTraitInfo<CargoInfo>() || i.HasTraitInfo<CarryallInfo>()
				|| i.HasTraitInfo<MinelayerInfo>() || i.HasTraitInfo<DroneCarrierInfo>() || i.HasTraitInfo<EssaimDronesInfo>()
				|| i.HasTraitInfo<ExplosionSansArmeInfo>())
				return false;

			if (i.HasTraitInfo<InfiltratesInfo>())
				return true;

			// Une arme qui ne vise que les alliés (soin, réparation) ne compte pas.
			var armes = i.TraitInfos<ArmamentInfo>();
			return armes.Any() ? armes.All(w => !w.TargetRelationships.HasRelationship(PlayerRelationship.Enemy))
				: !i.HasTraitInfo<AttackBaseInfo>();
		}

		/// <summary>Appareil envoyé par un pouvoir spécial, jamais ceux qu'on construit.</summary>
		public static bool DePouvoir(Actor a) { return a.Info.HasTraitInfo<AppareilDePouvoirInfo>(); }

		static bool Concernee(Actor a)
		{
			return !a.IsDead && a.IsInWorld && ConcerneeParType(a.Info) && !Libre(a);
		}

		// PERF: ne dépend que du type de l'unité.
		static readonly ConditionalWeakTable<ActorInfo, object> Concernees = new();
		static bool ConcerneeParType(ActorInfo type) { return (bool)Concernees.GetValue(type, i => CalculerConcernee(i)); }

		static bool CalculerConcernee(ActorInfo i)
		{
			if (i.HasTraitInfo<HarvesterInfo>() || i.HasTraitInfo<AppareilDePouvoirInfo>())
				return false;

			var avion = i.TraitInfoOrDefault<AircraftInfo>();
			return avion == null || avion.CanHover;
		}

		/// <summary>Bloque les entrées et surveille les unités déjà dedans.</summary>
		public void Surveiller(int tick, Action<Player, Player> premiereEntree, Action<Player, Player> violation)
		{
			foreach (var a in suivis.Keys.Where(a => a.IsDead || a.Disposed || (a.Owner != j1 && a.Owner != j2)).ToList())
				suivis.Remove(a);

			var dedansAvant = suivis.Where(s => s.Value.Entree >= 0).Select(s => s.Key.Owner).ToHashSet();
			var entres = new HashSet<Player>();
			var fautifs = new HashSet<Player>();
			foreach (var am in world.ActorsWithTrait<IMove>().Where(x => x.Actor.Owner == j1 || x.Actor.Owner == j2).ToList())
			{
				var a = am.Actor;
				if ((a.Owner != j1 && a.Owner != j2) || !Concernee(a))
					continue;

				var hote = a.Owner == j1 ? j2 : j1;
				if (!suivis.TryGetValue(a, out var s))
					suivis[a] = s = new Suivi();

				if (!Contient(hote, a.Location))
				{
					s.Dehors = a.Location;
					s.Entree = -1;
					s.Toleree = false;
					continue;
				}

				if (s.Dehors != null && Contient(hote, s.Dehors.Value))
				{
					s.Dehors = null;
					s.Entree = -1;
					s.Toleree = true;
				}

				if (s.Toleree && !a.Owner.IsBot)
					continue;

				if (s.Dehors != null)
				{
					if (tick - s.Renvoi >= info.IntervalleRenvoi)
						Renvoyer(a, am.Trait, s, s.Dehors.Value, 0, tick);
				}
				else if (a.Owner.IsBot && tick - s.Renvoi >= 5 * info.IntervalleRenvoi)
				{
					var maison = world.ActorsHavingTrait<Building>()
						.Where(b => b.Owner == a.Owner && !b.IsDead && b.IsInWorld && !b.Info.HasTraitInfo<LineBuildInfo>())
						.OrderBy(b => (b.Location - a.Location).LengthSquared).ThenBy(b => b.ActorID).FirstOrDefault();
					if (maison != null)
						Renvoyer(a, am.Trait, s, maison.Location, 5, tick);
				}

				if (s.Entree < 0)
				{
					s.Entree = tick;
					if (s.Dehors == null)
						entres.Add(a.Owner);
				}
				else if (!a.Owner.IsBot && tick - s.Entree >= info.DelaiSortie)
					fautifs.Add(a.Owner);
			}

			foreach (var p in new[] { j1, j2 })
			{
				var hote = p == j1 ? j2 : j1;
				if (entres.Contains(p) && !dedansAvant.Contains(p))
					premiereEntree(p, hote);

				if (fautifs.Contains(p))
					violation(p, hote);
			}
		}

		static void Renvoyer(Actor a, IMove move, Suivi s, CPos vers, int proche, int tick)
		{
			s.Renvoi = tick;
			a.CancelActivity();
			a.QueueActivity(move.MoveTo(vers, proche, evaluateNearestMovableCell: true));
		}
	}

	[Desc("Aircraft sent by a support power: free to enter and strike the other side's zone during a ceasefire.")]
	public class AppareilDePouvoirInfo : TraitInfo<AppareilDePouvoir> { }

	public class AppareilDePouvoir { }

	[Desc("Harmful unit without any Armament (MAD tank...): treated as armed during a ceasefire.")]
	public class ExplosionSansArmeInfo : TraitInfo<ExplosionSansArme> { }

	public class ExplosionSansArme { }
}
