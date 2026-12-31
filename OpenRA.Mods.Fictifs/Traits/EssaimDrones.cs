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
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Essaim de drones (Caimán) : le véhicule embarque ses micro-drones FPV, qui y rechargent
	// leur batterie. Différences avec DroneCarrier (porte-drones navals) :
	//  - les drones sont rangés à bord : ils n'existent dans le monde que pendant une sortie ;
	//  - chaque drone a une batterie (BatterieDrone) qui se vide en vol et se recharge à bord ;
	//  - un drone perdu (écrasé sur sa cible, abattu, batterie vide) est remplacé un par un.
	// Lancement : automatique sur l'infanterie ennemie proche (sauf en « Tenir le feu » ou
	// « Riposter »), et une salve à chaque ordre d'attaque donné au véhicule.

	[Desc("Carries drones with a battery (" + nameof(BatterieDrone) + "). Docked drones recharge;",
		"launched drones fly back to dock before their battery runs out.")]
	public class EssaimDronesInfo : TraitInfo, Requires<IOccupySpaceInfo>
	{
		[ActorReference]
		[FieldLoader.Require]
		[Desc("Drone actor type. Must have the " + nameof(BatterieDrone) + " trait.")]
		public readonly string Drone = null;

		[Desc("Number of drones carried.")]
		public readonly int Capacity = 16;

		[Desc("Charge points gained per tick by each docked drone (the drone drains 1 per tick in flight).")]
		public readonly int RechargeRate = 1;

		[Desc("A docked drone is launched only above this battery percentage.")]
		public readonly int LaunchThreshold = 75;

		[Desc("Ticks to replace one lost drone. The replacement starts with an empty battery.")]
		public readonly int RebuildDelay = 250;

		[Desc("Enemies of these types within AutoLaunchRange get drones sent automatically.")]
		public readonly BitSet<TargetableType> AutoTargets = new("Infantry");

		[Desc("Range of the automatic launches.")]
		public readonly WDist AutoLaunchRange = WDist.FromCells(8);

		[Desc("At most this many drones are sent automatically at the same target.")]
		public readonly int DronesPerAutoTarget = 2;

		[Desc("Drones launched by one attack order given to the carrier.")]
		public readonly int SalvoSize = 4;

		[Desc("An attack order farther than this launches no drones.")]
		public readonly WDist OrderLaunchRange = WDist.FromCells(12);

		[Desc("Ticks between two launches.")]
		public readonly int LaunchInterval = 6;

		[Desc("Ticks between two scans for automatic targets.")]
		public readonly int ScanInterval = 15;

		[Desc("A returning drone docks within this horizontal distance of the carrier.")]
		public readonly WDist DockRange = new(1024);

		public override object Create(ActorInitializer init) { return new EssaimDrones(init.Self, this); }
	}

	public class EssaimDrones : ITick, IResolveOrder, ISelectionBar, INotifyKilled, INotifyOwnerChanged
	{
		public readonly EssaimDronesInfo Info;
		readonly BatterieDroneInfo batterieInfo;
		readonly int altitude;

		// Charge des drones à bord, et drones en vol avec leur cible (null : pas d'attaque automatique).
		readonly List<int> aBord = new();
		readonly Dictionary<Actor, Actor> enVol = new();
		readonly Queue<Target> salves = new();

		AutoTarget autoTarget;
		int rebuildTicks;
		int launchTicks;
		int scanTicks;

		public EssaimDrones(Actor self, EssaimDronesInfo info)
		{
			Info = info;
			var drone = self.World.Map.Rules.Actors[info.Drone];
			batterieInfo = drone.TraitInfo<BatterieDroneInfo>();
			altitude = drone.TraitInfoOrDefault<AircraftInfo>()?.CruiseAltitude.Length ?? 0;

			// Livré avec tous ses drones chargés.
			for (var i = 0; i < info.Capacity; i++)
				aBord.Add(batterieInfo.Capacity);
		}

		public int Capacity => Info.Capacity;
		public int EnVol => enVol.Count;

		// Pour les pips : une valeur par drone à bord, vrai si prêt à décoller.
		public IEnumerable<bool> Prets
		{
			get { return aBord.Select(c => c * 100 >= Info.LaunchThreshold * batterieInfo.Capacity); }
		}

		void ITick.Tick(Actor self)
		{
			autoTarget ??= self.TraitOrDefault<AutoTarget>();

			// Drones perdus : écrasés sur leur cible, abattus, à court de batterie ou capturés.
			// PERF: pas de liste quand aucun drone n'est en vol.
			if (enVol.Count > 0)
				foreach (var d in enVol.Keys.Where(d => d.IsDead || d.Owner != self.Owner).ToList())
					enVol.Remove(d);

			for (var i = 0; i < aBord.Count; i++)
				aBord[i] = System.Math.Min(batterieInfo.Capacity, aBord[i] + Info.RechargeRate);

			if (aBord.Count + enVol.Count < Info.Capacity)
			{
				if (++rebuildTicks >= Info.RebuildDelay)
				{
					rebuildTicks = 0;
					aBord.Add(0);
				}
			}
			else
				rebuildTicks = 0;

			Apponter(self);

			if (launchTicks > 0)
				launchTicks--;

			if (++scanTicks >= Info.ScanInterval)
			{
				scanTicks = 0;
				if (salves.Count == 0)
					LancementAutomatique(self);
			}

			// Salves en attente : un drone toutes les LaunchInterval images.
			while (salves.Count > 0 && launchTicks == 0)
			{
				var t = salves.Peek();
				if (!t.IsValidFor(self) || t.Type == TargetType.Invalid)
				{
					salves.Dequeue();
					continue;
				}

				if (!Lancer(self, t, null))
				{
					salves.Clear();
					break;
				}

				salves.Dequeue();
			}
		}

		void Apponter(Actor self)
		{
			if (!self.IsInWorld || enVol.Count == 0)
				return;

			foreach (var d in enVol.Keys.OrderBy(a => a.ActorID).ToList())
			{
				if (!d.IsInWorld)
					continue;

				var batterie = d.Trait<BatterieDrone>();
				if (!batterie.RentreAuPorteur)
					continue;

				if ((d.CenterPosition - self.CenterPosition).HorizontalLengthSquared > Info.DockRange.LengthSquared)
					continue;

				enVol.Remove(d);
				aBord.Add(batterie.Charge);
				self.World.AddFrameEndTask(w => d.Dispose());
			}
		}

		void LancementAutomatique(Actor self)
		{
			if (!self.IsInWorld || launchTicks > 0)
				return;

			if (autoTarget != null && autoTarget.Stance <= UnitStance.ReturnFire)
				return;

			var cible = self.World.FindActorsInCircle(self.CenterPosition, Info.AutoLaunchRange)
				.Where(a => !a.IsDead && a.IsInWorld
					&& self.Owner.RelationshipWith(a.Owner) == PlayerRelationship.Enemy
					&& a.GetEnabledTargetTypes().Overlaps(Info.AutoTargets)
					&& a.CanBeViewedByPlayer(self.Owner)
					&& enVol.Values.Count(v => v == a) < Info.DronesPerAutoTarget)
				.OrderBy(a => (a.CenterPosition - self.CenterPosition).HorizontalLengthSquared)
				.ThenBy(a => a.ActorID)
				.FirstOrDefault();

			if (cible != null)
				Lancer(self, Target.FromActor(cible), cible);
		}

		// Fait décoller le drone le plus chargé, s'il l'est assez. Renvoie faux sinon.
		bool Lancer(Actor self, Target cible, Actor cibleAuto)
		{
			if (!self.IsInWorld || aBord.Count == 0)
				return false;

			var meilleur = 0;
			for (var i = 1; i < aBord.Count; i++)
				if (aBord[i] > aBord[meilleur])
					meilleur = i;

			var charge = aBord[meilleur];
			if (charge * 100 < Info.LaunchThreshold * batterieInfo.Capacity)
				return false;

			aBord.RemoveAt(meilleur);
			launchTicks = Info.LaunchInterval;

			var facing = self.TraitOrDefault<IFacing>()?.Facing ?? WAngle.Zero;
			var drone = self.World.CreateActor(false, Info.Drone, new TypeDictionary
			{
				new OwnerInit(self.Owner),
				new CenterPositionInit(self.CenterPosition + new WVec(0, 0, altitude)),
				new FacingInit(facing),
			});

			drone.Trait<BatterieDrone>().Lier(self, charge);
			enVol[drone] = cibleAuto;

			self.World.AddFrameEndTask(w =>
			{
				if (drone.Disposed)
					return;

				w.Add(drone);
				var attaque = new Order("Attack", drone, cible, false);
				foreach (var ro in drone.TraitsImplementing<IResolveOrder>())
					ro.ResolveOrder(drone, attaque);
			});

			return true;
		}

		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			// Un ordre d'attaque au véhicule lance aussi une salve de drones (cibles assez proches).
			if (order.OrderString != "Attack" && order.OrderString != "ForceAttack")
				return;

			if (order.Target.Type != TargetType.Actor && order.Target.Type != TargetType.FrozenActor)
				return;

			if ((order.Target.CenterPosition - self.CenterPosition).HorizontalLengthSquared > Info.OrderLaunchRange.LengthSquared)
				return;

			if (!order.Queued)
				salves.Clear();

			for (var i = 0; i < Info.SalvoSize; i++)
				salves.Enqueue(order.Target);
		}

		float ISelectionBar.GetValue()
		{
			// Remplacement d'un drone perdu en cours.
			return rebuildTicks > 0 ? (float)rebuildTicks / Info.RebuildDelay : 0;
		}

		Color ISelectionBar.GetColor() { return Color.Cyan; }

		bool ISelectionBar.DisplayWhenEmpty => false;

		void INotifyKilled.Killed(Actor self, AttackInfo e)
		{
			// Les drones à bord sont perdus. Ceux en vol, sans base, volent jusqu'à épuisement.
			aBord.Clear();
			salves.Clear();
		}

		void INotifyOwnerChanged.OnOwnerChanged(Actor self, Player oldOwner, Player newOwner)
		{
			// Déjà dans une tâche de fin d'image (Actor.ChangeOwner) : les drones suivent aussitôt.
			foreach (var d in enVol.Keys.Where(d => !d.IsDead))
				d.ChangeOwnerSync(newOwner);
		}
	}
}
