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
using OpenRA.GameRules;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Piétinement (Maxi Panard) : en marchant, il frappe du pied les ennemis au sol trop gros pour être
	// écrasés (défenses, bâtiments, navires échoués, unités non écrasables) qui touchent son chemin.
	// Les unités écrasables ne sont pas concernées : elles sont écrasées (Crushable). Jamais les alliés
	// ni ses propres unités. Chaque cible ne prend un coup qu'une fois par Intervalle.
	[Desc("Damages the enemy ground actors too big to be crushed that are close to the actor while it walks.")]
	public class PietinementInfo : ConditionalTraitInfo
	{
		[WeaponReference]
		[FieldLoader.Require]
		[Desc("Weapon detonated on each trampled actor.")]
		public readonly string Weapon = null;

		[Desc("Ticks between two stomps.")]
		public readonly int Intervalle = 15;

		[Desc("Actors whose footprint is this close to the actor's center are hit.")]
		public readonly WDist Portee = new(1536);

		public WeaponInfo WeaponInfo { get; private set; }

		public override object Create(ActorInitializer init) { return new Pietinement(this); }

		public override void RulesetLoaded(Ruleset rules, ActorInfo ai)
		{
			base.RulesetLoaded(rules, ai);
			if (!rules.Weapons.TryGetValue(Weapon.ToLowerInvariant(), out var w))
				throw new YamlException($"Weapons Ruleset does not contain an entry '{Weapon.ToLowerInvariant()}'");

			WeaponInfo = w;
		}
	}

	public class Pietinement : ConditionalTrait<PietinementInfo>, ITick
	{
		WPos dernierePosition;
		int attente;
		Mobile mobile;

		public Pietinement(PietinementInfo info)
			: base(info) { }

		protected override void Created(Actor self)
		{
			mobile = self.TraitOrDefault<Mobile>();
			dernierePosition = self.CenterPosition;
			base.Created(self);
		}

		void ITick.Tick(Actor self)
		{
			if (IsTraitDisabled || --attente > 0)
				return;

			attente = Info.Intervalle;
			var pos = self.CenterPosition;
			var marche = pos != dernierePosition;
			dernierePosition = pos;
			if (!marche || mobile == null)
				return;

			var crushes = mobile.Locomotor.Info.Crushes;
			var cibles = new List<Actor>();
			foreach (var a in self.World.FindActorsInCircle(pos, Info.Portee + new WDist(1024)))
			{
				if (a == self || a.IsDead || !a.IsInWorld || self.Owner.RelationshipWith(a.Owner) != PlayerRelationship.Enemy
						|| a.Info.HasTraitInfo<HuskInfo>())
					continue;

				// Au sol seulement (pas l'aviation en vol).
				if (self.World.Map.DistanceAboveTerrain(a.CenterPosition).Length > 256)
					continue;

				// Écrasable : c'est le travail de Crushable.
				if (a.TraitsImplementing<ICrushable>().Any(c => c.CrushableBy(a, self, crushes)))
					continue;

				if (!TouchePied(a, pos))
					continue;

				if (Info.WeaponInfo.IsValidAgainst(a, self))
					cibles.Add(a);
			}

			// Un impact peut en tuer un autre de la liste (dégâts de zone) : une cible morte donne une
			// Target invalide, et ShakeScreenWarhead plantait alors la partie de tous les joueurs.
			foreach (var a in cibles)
				if (!a.IsDead && a.IsInWorld)
					Info.WeaponInfo.Impact(Target.FromActor(a), self);
		}

		bool TouchePied(Actor a, WPos pos)
		{
			// Bâtiments : distance à la case de leur emprise la plus proche ; autres : à leur centre.
			var b = a.TraitOrDefault<Building>();
			if (b != null)
			{
				foreach (var c in b.Info.OccupiedTiles(a.Location))
					if ((a.World.Map.CenterOfCell(c) - pos).HorizontalLengthSquared <= Info.Portee.LengthSquared)
						return true;

				return false;
			}

			return (a.CenterPosition - pos).HorizontalLengthSquared <= Info.Portee.LengthSquared;
		}
	}
}
