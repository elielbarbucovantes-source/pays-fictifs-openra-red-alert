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
using OpenRA.Mods.Common.Traits;

namespace OpenRA.Mods.Common.Pathfinder
{
	/// <summary>
	/// Proves that no path exists between two sets of cells, much faster than an A* search that has to exhaust
	/// every reachable cell before giving up. This is a plain flood fill grown from both ends at once.
	/// </summary>
	/// <remarks>
	/// The fill ignores height differences, custom costs and the rules for changing layer. It can therefore reach
	/// every cell that a path search can reach, and maybe more: if the two ends don't meet, there is no path.
	/// If they do meet nothing is proved and the path search must go on.
	/// </remarks>
	static class PathFlood
	{
		// PERF: The simulation is single threaded, so the same storage is reused by every fill.
		// A cell is marked for the current fill when its value is one of the last three stamps.
		static int[] marks = Array.Empty<int>();
		static CPos[] queueA = Array.Empty<CPos>();
		static CPos[] queueB = Array.Empty<CPos>();
		static int stamp;

		public static bool ProvesUnreachable(
			World world, Locomotor locomotor, Actor self, BlockedByActor check, Actor ignoreActor,
			List<CPos> fromA, List<CPos> fromB)
		{
			var map = world.Map;
			var gridType = map.Grid.Type;
			var width = map.MapSize.X;
			var size = width * map.MapSize.Y;
			if (marks.Length < size)
			{
				marks = new int[size];
				queueA = new CPos[size];
				queueB = new CPos[size];
				stamp = 0;
			}

			if (stamp > int.MaxValue - 8)
			{
				Array.Clear(marks, 0, marks.Length);
				stamp = 0;
			}

			var blocked = stamp + 1;
			var markA = stamp + 2;
			var markB = stamp + 3;
			stamp += 3;

			// The ends themselves may be inaccessible: a unit can leave a blocked cell.
			if (!Seed(fromA, markA, markB, queueA, out var endA) || !Seed(fromB, markB, markA, queueB, out var endB))
				return false;

			var layers = world.GetCustomMovementLayers();
			var startA = 0;
			var startB = 0;
			while (startA < endA && startB < endB)
				if (!Grow(queueA, ref startA, ref endA, markA, markB) || !Grow(queueB, ref startB, ref endB, markB, markA))
					return false;

			return true;

			int Index(CPos cell)
			{
				var uv = cell.ToMPos(gridType);
				return uv.V * width + uv.U;
			}

			// Returns false if the two ends share a cell, or if one of them is outside of the map:
			// a search in reverse accepts such a target, so nothing can be proved.
			bool Seed(List<CPos> cells, int own, int other, CPos[] queue, out int end)
			{
				end = 0;
				foreach (var cell in cells)
				{
					var ground = new CPos(cell.X, cell.Y);
					if (!map.Contains(ground))
						return false;

					var i = Index(ground);
					if (marks[i] == other)
						return false;

					if (marks[i] == own)
						continue;

					marks[i] = own;
					queue[end++] = ground;
				}

				return true;
			}

			// Returns false if the two ends have met.
			bool Grow(CPos[] queue, ref int start, ref int end, int own, int other)
			{
				var cell = queue[start++];
				foreach (var direction in CVec.Directions)
				{
					var neighbor = cell + direction;
					if (!map.Contains(neighbor))
						continue;

					var i = Index(neighbor);
					var mark = marks[i];
					if (mark == other)
						return false;

					if (mark == own || mark == blocked)
						continue;

					if (!CanEnter(neighbor))
					{
						marks[i] = blocked;
						continue;
					}

					marks[i] = own;
					queue[end++] = neighbor;
				}

				return true;
			}

			// All the layers of a cell are merged into a single one.
			bool CanEnter(CPos ground)
			{
				if (locomotor.MovementCostToEnterCell(self, ground, check, ignoreActor) != PathGraph.MovementCostForUnreachableCell)
					return true;

				foreach (var layer in layers)
					if (layer != null && layer.EnabledForLocomotor(locomotor.Info) &&
						locomotor.MovementCostToEnterCell(self, new CPos(ground.X, ground.Y, layer.Index), check, ignoreActor)
							!= PathGraph.MovementCostForUnreachableCell)
						return true;

				return false;
			}
		}
	}
}
