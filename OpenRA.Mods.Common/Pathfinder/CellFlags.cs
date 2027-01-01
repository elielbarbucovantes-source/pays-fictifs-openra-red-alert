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

namespace OpenRA.Mods.Common.Pathfinder
{
	/// <summary>PERF: A set of cells of the map and its custom movement layers, with one flag for each cell.</summary>
	sealed class CellFlags
	{
		readonly Map map;
		readonly CellLayer<bool>[] layers;

		public CellFlags(Map map, int layerCount)
		{
			this.map = map;
			layers = new CellLayer<bool>[layerCount];
		}

		public bool Contains(CPos cell)
		{
			var layer = layers[cell.Layer];
			return layer != null && layer.TryGetValue(cell, out var value) && value;
		}

		/// <summary>Returns true if the cell wasn't in the set.</summary>
		public bool Add(CPos cell)
		{
			var layer = layers[cell.Layer] ??= new CellLayer<bool>(map);
			if (!layer.TryGetValue(cell, out var value) || value)
				return false;

			layer[cell] = true;
			return true;
		}

		/// <summary>Returns true if the cell was in the set.</summary>
		public bool Remove(CPos cell)
		{
			if (!Contains(cell))
				return false;

			layers[cell.Layer][cell] = false;
			return true;
		}
	}
}
