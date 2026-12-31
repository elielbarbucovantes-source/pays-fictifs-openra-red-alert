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
using OpenRA.GameRules;
using OpenRA.Mods.Common.Warheads;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Warheads
{
	[Desc("Makes the affected players forget what they had explored around the impact:",
		"the cells go back to black shroud, except those they currently see.",
		"Used by the Australouis seaplane (Cormoran) and its fog of sprayed water.")]
	public class ReshroudWarhead : Warhead
	{
		[Desc("Radius of the area that goes back to shroud.")]
		public readonly WDist Range = new(6144);

		[Desc("Players affected, relative to the firing player.")]
		public readonly PlayerRelationship AffectedPlayers = PlayerRelationship.Enemy;

		public override void DoImpact(in Target target, WarheadArgs args)
		{
			var firedBy = args.SourceActor;
			if (firedBy == null)
				return;

			var world = firedBy.World;
			var cells = Shroud.ProjectedCellsInRange(world.Map, args.ImpactPosition, WDist.Zero, Range);

			foreach (var player in world.Players)
			{
				if (player.NonCombatant || !AffectedPlayers.HasRelationship(firedBy.Owner.RelationshipWith(player)))
					continue;

				Forget(player.Shroud, cells);
			}
		}

		static void Forget(Shroud shroud, IEnumerable<PPos> cells)
		{
			if (shroud == null || shroud.Disabled || shroud.ExploreMapEnabled)
				return;

			shroud.ForgetProjectedCells(cells);
		}
	}
}
