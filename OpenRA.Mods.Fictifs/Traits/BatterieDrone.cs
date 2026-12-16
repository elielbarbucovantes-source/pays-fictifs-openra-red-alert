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

using OpenRA.Activities;
using OpenRA.Mods.Common.Activities;
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Batterie d'un drone d'EssaimDrones : se vide d'un point par image en vol. Le drone rentre
	// apponter dès qu'il n'a plus que de quoi rejoindre son porteur (plus une marge), ou dès
	// qu'il n'a plus rien à faire. Batterie vide : il s'écrase. Porteur détruit : il vole
	// jusqu'à épuisement. Désactivé (RequiresCondition) pendant le piqué final.

	[Desc("Battery of a drone launched by " + nameof(EssaimDrones) + ".")]
	public class BatterieDroneInfo : ConditionalTraitInfo, Requires<AircraftInfo>
	{
		[Desc("Flight time on a full battery, in ticks.")]
		public readonly int Capacity = 250;

		[Desc("Extra ticks of charge kept for the way back.")]
		public readonly int ReturnMargin = 25;

		[Desc("Ticks between two checks of the way back.")]
		public readonly int CheckInterval = 5;

		public override object Create(ActorInitializer init) { return new BatterieDrone(this); }
	}

	public class BatterieDrone : ConditionalTrait<BatterieDroneInfo>, ITick, ISelectionBar
	{
		Actor porteur;
		Activity retour;
		Aircraft aircraft;
		int checkTicks;

		public BatterieDrone(BatterieDroneInfo info)
			: base(info)
		{
			Charge = info.Capacity;
		}

		public int Charge { get; private set; }

		// Vrai quand le drone vole vers son porteur pour apponter (et non pour un autre ordre).
		// Arrivé au bout du vol de retour, il est oisif : il reste « rentrant » jusqu'à un autre ordre.
		public bool RentreAuPorteur => retour != null && porteur != null && !porteur.IsDead
			&& (IsCurrent(retour) || drone.IsIdle || drone.CurrentActivity is FlyIdle);

		Actor drone;

		bool IsCurrent(Activity a) => a != null && drone != null && drone.CurrentActivity == a;

		public void Lier(Actor porteur, int charge)
		{
			this.porteur = porteur;
			Charge = charge;
		}

		protected override void Created(Actor self)
		{
			drone = self;
			aircraft = self.Trait<Aircraft>();
			base.Created(self);
		}

		void ITick.Tick(Actor self)
		{
			if (!self.IsInWorld || self.IsDead)
				return;

			if (--Charge <= 0)
			{
				// Batterie vide : chute.
				self.Kill(self);
				return;
			}

			if (IsTraitDisabled || porteur == null || porteur.IsDead || !porteur.IsInWorld)
				return;

			if (++checkTicks < Info.CheckInterval)
				return;

			checkTicks = 0;
			if (IsCurrent(retour))
				return;

			var distance = (porteur.CenterPosition - self.CenterPosition).HorizontalLength;
			var vitesse = System.Math.Max(1, aircraft.Info.Speed);
			var necessaire = distance / vitesse + Info.ReturnMargin;
			var oisif = self.IsIdle || self.CurrentActivity is FlyIdle;

			if (Charge <= necessaire || oisif)
			{
				retour = new Fly(self, Target.FromActor(porteur), WDist.Zero, null, Color.Cyan);
				self.QueueActivity(false, retour);
			}
		}

		float ISelectionBar.GetValue() { return IsTraitDisabled ? 0 : (float)Charge / Info.Capacity; }

		Color ISelectionBar.GetColor()
		{
			return Charge * 3 < Info.Capacity ? Color.Red : Color.Yellow;
		}

		bool ISelectionBar.DisplayWhenEmpty => false;
	}
}
