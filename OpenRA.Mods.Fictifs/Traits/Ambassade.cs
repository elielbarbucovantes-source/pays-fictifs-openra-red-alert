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
using System.Linq;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	[Desc("An embassy: its owner can propose ceasefires (" + nameof(Diplomatie) + ") while an ambassador is inside.",
		"The Cargo trait must only accept ambassadors.")]
	public class AmbassadeInfo : TraitInfo<Ambassade>, Requires<CargoInfo> { }

	public class Ambassade : INotifyKilled
	{
		/// <summary>Le joueur a-t-il une ambassade occupée par un ambassadeur ?</summary>
		public static bool Occupee(Player p)
		{
			return p.World.ActorsWithTrait<Ambassade>().Any(a => a.Actor.Owner == p && !a.Actor.IsDead && a.Actor.IsInWorld
				&& a.Actor.Trait<Cargo>().PassengerCount > 0);
		}

		void INotifyKilled.Killed(Actor self, AttackInfo e)
		{
			var fautif = e.Attacker?.Owner;
			if (fautif == null || fautif == self.Owner || fautif.NonCombatant)
				return;

			fautif.PlayerActor.TraitOrDefault<SanctionAmbassade>()?.Punir(fautif, self.Owner);
		}
	}

	[TraitLocation(SystemActors.Player)]
	[Desc("Punishes a player who destroys an embassy: everything they own sees less far.")]
	public class SanctionAmbassadeInfo : TraitInfo
	{
		[Desc("Vision range, in percent, of a punished player.")]
		public readonly int Vision = 50;

		[Desc("Duration in ticks. 0: until the end of the game.")]
		public readonly int Duree = 0;

		public override object Create(ActorInitializer init) { return new SanctionAmbassade(this); }
	}

	public class SanctionAmbassade : ITick, ISync
	{
		readonly SanctionAmbassadeInfo info;

		[Sync]
		bool puni;

		[Sync]
		int reste;

		public SanctionAmbassade(SanctionAmbassadeInfo info) { this.info = info; }

		public int Vision => puni ? info.Vision : 100;

		// Une deuxième ambassade détruite prolonge la sanction, sans réduire encore la vision.
		public void Punir(Player fautif, Player victime)
		{
			reste = info.Duree;
			if (!puni)
				TextNotificationsManager.AddSystemLine("Diplomatie",
					$"{fautif.PlayerName} a détruit l'ambassade de {victime.PlayerName} : sa vision est réduite de {100 - info.Vision} %"
					+ (info.Duree > 0 ? $" pendant {info.Duree / 1500} min." : "."));

			puni = true;
			PrevenirUnites(fautif);
		}

		// La vision des unités n'est recalculée que si on leur signale un changement.
		static void PrevenirUnites(Player joueur)
		{
			foreach (var rs in joueur.World.ActorsWithTrait<RevealsShroud>())
				if (rs.Actor.Owner == joueur)
					rs.Trait.RangeModifierChanged(rs.Actor);
		}

		void ITick.Tick(Actor self)
		{
			if (puni && info.Duree > 0 && --reste <= 0)
			{
				puni = false;
				PrevenirUnites(self.Owner);
				TextNotificationsManager.AddTransientLine("Votre vision est rétablie.", self.Owner);
			}
		}
	}

	[Desc("Applies the owner's " + nameof(SanctionAmbassade) + " to this actor's vision.")]
	public class VisionSanctionneeInfo : TraitInfo<VisionSanctionnee> { }

	public class VisionSanctionnee : IEventDrivenRevealsShroudModifier, INotifyCreated, INotifyOwnerChanged
	{
		SanctionAmbassade sanction;

		void INotifyCreated.Created(Actor self) { sanction = self.Owner.PlayerActor?.TraitOrDefault<SanctionAmbassade>(); }

		void INotifyOwnerChanged.OnOwnerChanged(Actor self, Player oldOwner, Player newOwner)
		{
			sanction = newOwner.PlayerActor?.TraitOrDefault<SanctionAmbassade>();
		}

		int IRevealsShroudModifier.GetRevealsShroudModifier() { return sanction?.Vision ?? 100; }
	}

	[Desc("Building that can be placed near any building of its owner, of an ally, or of an enemy",
		"whose building has been explored (humans only), whatever the lobby options about build radius are.")]
	public class BuildingChezAlliesInfo : BuildingInfo
	{
		[Desc("Largest distance, in cells, to a building that gives buildable area.")]
		public readonly int Distance = 8;

		public override object Create(ActorInitializer init) { return new Building(init, this); }

		// Seulement près d'un bâtiment déjà découvert : les cases permises ne doivent pas révéler une base.
		static bool ChezEnnemi(Player p, Actor a)
		{
			return !p.IsBot && !a.Owner.NonCombatant && a.OccupiesSpace.OccupiedCells().Any(o => p.Shroud.IsExplored(o.Cell));
		}

		public override bool IsCloseEnoughToBase(World world, Player p, ActorInfo ai, CPos topLeft)
		{
			if (p.PlayerActor.Trait<DeveloperMode>().BuildAnywhere)
				return true;

			var cases = Tiles(topLeft).ToArray();
			return world.ActorsHavingTrait<GivesBuildableArea>().Any(a => a.IsInWorld && !a.IsDead
				&& (a.Owner == p || a.Owner.RelationshipWith(p) == PlayerRelationship.Ally || ChezEnnemi(p, a))
				&& a.OccupiesSpace.OccupiedCells().Any(o => cases.Any(c =>
					Math.Max(Math.Abs(o.Cell.X - c.X), Math.Abs(o.Cell.Y - c.Y)) <= Distance)));
		}
	}
}
