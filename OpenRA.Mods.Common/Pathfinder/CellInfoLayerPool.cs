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

namespace OpenRA.Mods.Common.Pathfinder
{
	sealed class CellInfoLayerPool
	{
		const int MaxPoolSize = 4;
		readonly Stack<TrackedLayer> pool = new(MaxPoolSize);

		/// <summary>PERF: Most searches only visit a small part of the map, so only the visited cells are cleared.</summary>
		public sealed class TrackedLayer
		{
			readonly CellLayer<CellInfo> layer;
			readonly List<CPos> visited = new();
			readonly int maxVisited;

			public TrackedLayer(Map map)
			{
				layer = new CellLayer<CellInfo>(map);
				maxVisited = map.MapSize.X * map.MapSize.Y / 8;
			}

			public CellInfo this[CPos cell]
			{
				get => layer[cell];

				set
				{
					// Cells are always opened first
					if (value.Status == CellStatus.Open && visited.Count <= maxVisited)
						visited.Add(cell);

					layer[cell] = value;
				}
			}

			public void Clear()
			{
				if (visited.Count > maxVisited)
					layer.Clear();
				else
					foreach (var cell in visited)
						layer[cell] = default;

				visited.Clear();
			}
		}

		readonly Map map;

		public CellInfoLayerPool(Map map)
		{
			this.map = map;
		}

		public PooledCellInfoLayer Get()
		{
			return new PooledCellInfoLayer(this);
		}

		TrackedLayer GetLayer()
		{
			TrackedLayer layer = null;
			lock (pool)
				if (pool.Count > 0)
					layer = pool.Pop();

			// As the default value of CellInfo represents an Unvisited location,
			// we don't need to initialize the values in the layer,
			// we can just clear them to the defaults.
			if (layer == null)
				layer = new TrackedLayer(map);
			else
				layer.Clear();

			return layer;
		}

		void ReturnLayer(TrackedLayer layer)
		{
			lock (pool)
				if (pool.Count < MaxPoolSize)
					pool.Push(layer);
		}

		public sealed class PooledCellInfoLayer : IDisposable
		{
			CellInfoLayerPool layerPool;
			List<TrackedLayer> layers = new();

			public PooledCellInfoLayer(CellInfoLayerPool layerPool)
			{
				this.layerPool = layerPool;
			}

			public TrackedLayer GetLayer()
			{
				var layer = layerPool.GetLayer();
				layers.Add(layer);
				return layer;
			}

			public void Dispose()
			{
				if (layerPool != null)
					foreach (var layer in layers)
						layerPool.ReturnLayer(layer);

				layers = null;
				layerPool = null;
			}
		}
	}
}
