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
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Les 4 canons railgun de la Semelle céleste. Chaque canon a sa tourelle et son arme :
	// - automatique : il tire seul sur l'ennemi le plus proche dans AutoRange (les canons
	//   se répartissent les cibles) ;
	// - cible désignée (panneau de la Semelle) : il vise une unité ou un point jusqu'à la portée
	//   de l'arme (bien plus longue), puis revient en automatique quand la cible disparaît
	//   (une seule salve sur un point du sol).
	// Les armements ne sont reliés à aucun AttackBase actif : pas d'ordre d'attaque au clic droit,
	// la Semelle ne se jette pas au combat d'elle-même.
	[Desc("Drives several turreted armaments independently: automatic fire nearby, long-range designated targets.")]
	public class CanonsArcheInfo : ConditionalTraitInfo, Requires<ArmamentInfo>
	{
		[Desc("Armament name of each cannon, in order.")]
		public readonly string[] Armaments = { "canon1", "canon2", "canon3", "canon4" };

		[Desc("Automatic fire range (designated targets: up to the weapon's range).")]
		public readonly WDist AutoRange = WDist.FromCells(12);

		[Desc("Ticks between two scans for automatic targets.")]
		public readonly int ScanInterval = 7;

		[VoiceReference]
		public readonly string Voice = "Attack";

		public override object Create(ActorInitializer init) { return new CanonsArche(init.Self, this); }
	}

	public class CanonsArche : ConditionalTrait<CanonsArcheInfo>, INotifyCreated, ITick, IResolveOrder, IOrderVoice
	{
		public const string OrderCible = "CanonArcheCible";
		public const string OrderAuto = "CanonArcheAuto";

		// ExtraData des ordres : numéro du canon, ou Tous.
		public const uint Tous = 99;

		public sealed class Canon
		{
			public Armament Armament;
			public Turreted Turret;
			public Target Designee = Target.Invalid;
			public Target Auto = Target.Invalid;

			public bool ADesignee => Designee.Type != TargetType.Invalid;
			public Target Actuelle => ADesignee ? Designee : Auto;
		}

		readonly Actor self;
		Canon[] canons = Array.Empty<Canon>();
		IFacing facing;
		int ticks;

		public CanonsArche(Actor self, CanonsArcheInfo info)
			: base(info)
		{
			this.self = self;
		}

		public IReadOnlyList<Canon> Canons => canons;

		protected override void Created(Actor self)
		{
			facing = self.TraitOrDefault<IFacing>();
			var armaments = self.TraitsImplementing<Armament>().ToList();
			var turrets = self.TraitsImplementing<Turreted>().ToList();
			canons = Info.Armaments.Select(name =>
			{
				var a = armaments.FirstOrDefault(x => x.Info.Name == name);
				return a == null ? null : new Canon { Armament = a, Turret = turrets.FirstOrDefault(t => t.Name == a.Info.Turret) };
			}).Where(c => c != null).ToArray();

			base.Created(self);
		}

		public WDist PorteeMax(Canon c) { return c.Armament.MaxRange(); }

		public bool Valide(in Target t, Canon c, WDist portee)
		{
			switch (t.Type)
			{
				case TargetType.Actor:
					var a = t.Actor;
					return !a.IsDead && a.IsInWorld && a.CanBeViewedByPlayer(self.Owner)
						&& t.IsInRange(self.CenterPosition, portee)
						&& c.Armament.Weapon.IsValidAgainst(t, self.World, self);
				case TargetType.Terrain:
					return t.IsInRange(self.CenterPosition, portee);
				default:
					return false;
			}
		}

		void ITick.Tick(Actor self)
		{
			if (IsTraitDisabled || canons.Length == 0)
				return;

			var scan = ++ticks % Info.ScanInterval == 0;
			foreach (var c in canons)
			{
				if (c.Armament.IsTraitDisabled)
					continue;

				// Cible désignée : une unité disparue, hors de vue ou trop loin, ou un point du sol
				// devenu hors de portée (la Semelle a bougé), rend la main à l'automatique.
				if (c.ADesignee && !Valide(c.Designee, c, PorteeMax(c)))
					c.Designee = Target.Invalid;

				if (!c.ADesignee)
				{
					if (c.Auto.Type != TargetType.Invalid && !Valide(c.Auto, c, Info.AutoRange))
						c.Auto = Target.Invalid;

					if (c.Auto.Type == TargetType.Invalid && scan)
						c.Auto = ChercherCible(c);
				}

				var cible = c.Actuelle;
				if (cible.Type == TargetType.Invalid)
					continue;

				c.Turret?.FaceTarget(self, cible);
				var tir = c.Armament.CheckFire(self, facing, cible);

				// Un point du sol : une seule salve, puis retour en automatique.
				if (tir != null && c.ADesignee && c.Designee.Type == TargetType.Terrain)
					c.Designee = Target.Invalid;
			}
		}

		Target ChercherCible(Canon c)
		{
			var deja = canons.Where(o => o != c && o.Auto.Type == TargetType.Actor).Select(o => o.Auto.Actor).ToHashSet();
			Actor meilleur = null;
			var meilleurScore = long.MaxValue;
			foreach (var a in self.World.FindActorsInCircle(self.CenterPosition, Info.AutoRange))
			{
				if (a.IsDead || !a.IsInWorld || self.Owner.RelationshipWith(a.Owner) != PlayerRelationship.Enemy)
					continue;

				var t = Target.FromActor(a);
				if (!Valide(t, c, Info.AutoRange))
					continue;

				// Les canons se répartissent les cibles : une cible déjà visée compte comme plus lointaine.
				var score = (a.CenterPosition - self.CenterPosition).HorizontalLengthSquared;
				if (deja.Contains(a))
					score += Info.AutoRange.LengthSquared;

				if (score < meilleurScore)
				{
					meilleurScore = score;
					meilleur = a;
				}
			}

			return meilleur != null ? Target.FromActor(meilleur) : Target.Invalid;
		}

		IEnumerable<Canon> Choisis(uint extra)
		{
			if (extra == Tous)
				return canons;

			return extra < canons.Length ? new[] { canons[extra] } : Enumerable.Empty<Canon>();
		}

		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString == OrderCible)
			{
				var t = order.Target;
				if (t.Type == TargetType.FrozenActor)
					t = t.FrozenActor.Actor != null && t.FrozenActor.Actor.CanBeViewedByPlayer(self.Owner)
						? Target.FromActor(t.FrozenActor.Actor) : Target.FromPos(t.CenterPosition);

				if (t.Type != TargetType.Actor && t.Type != TargetType.Terrain)
					return;

				foreach (var c in Choisis(order.ExtraData))
				{
					if (t.Type == TargetType.Actor && !c.Armament.Weapon.IsValidAgainst(t, self.World, self))
						continue;

					c.Designee = t;
				}
			}
			else if (order.OrderString == OrderAuto)
			{
				foreach (var c in Choisis(order.ExtraData))
					c.Designee = Target.Invalid;
			}
			else if (order.OrderString == "Stop")
			{
				foreach (var c in canons)
					c.Designee = Target.Invalid;
			}
		}

		string IOrderVoice.VoicePhraseForOrder(Actor self, Order order)
		{
			return order.OrderString == OrderCible ? Info.Voice : null;
		}
	}
}
