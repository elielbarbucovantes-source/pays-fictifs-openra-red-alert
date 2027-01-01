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

namespace OpenRA.Traits
{
	[TraitLocation(SystemActors.Player | SystemActors.EditorPlayer)]
	[Desc("Required for shroud and fog visibility checks. Add this to the player actor.")]
	public class ShroudInfo : TraitInfo, ILobbyOptions
	{
		[TranslationReference]
		[Desc("Descriptive label for the fog checkbox in the lobby.")]
		public readonly string FogCheckboxLabel = "checkbox-fog-of-war.label";

		[TranslationReference]
		[Desc("Tooltip description for the fog checkbox in the lobby.")]
		public readonly string FogCheckboxDescription = "checkbox-fog-of-war.description";

		[Desc("Default value of the fog checkbox in the lobby.")]
		public readonly bool FogCheckboxEnabled = true;

		[Desc("Prevent the fog enabled state from being changed in the lobby.")]
		public readonly bool FogCheckboxLocked = false;

		[Desc("Whether to display the fog checkbox in the lobby.")]
		public readonly bool FogCheckboxVisible = true;

		[Desc("Display order for the fog checkbox in the lobby.")]
		public readonly int FogCheckboxDisplayOrder = 0;

		[TranslationReference]
		[Desc("Descriptive label for the explored map checkbox in the lobby.")]
		public readonly string ExploredMapCheckboxLabel = "checkbox-explored-map.label";

		[TranslationReference]
		[Desc("Tooltip description for the explored map checkbox in the lobby.")]
		public readonly string ExploredMapCheckboxDescription = "checkbox-explored-map.description";

		[Desc("Default value of the explore map checkbox in the lobby.")]
		public readonly bool ExploredMapCheckboxEnabled = false;

		[Desc("Prevent the explore map enabled state from being changed in the lobby.")]
		public readonly bool ExploredMapCheckboxLocked = false;

		[Desc("Whether to display the explore map checkbox in the lobby.")]
		public readonly bool ExploredMapCheckboxVisible = true;

		[Desc("Display order for the explore map checkbox in the lobby.")]
		public readonly int ExploredMapCheckboxDisplayOrder = 0;

		IEnumerable<LobbyOption> ILobbyOptions.LobbyOptions(MapPreview map)
		{
			yield return new LobbyBooleanOption(map, "explored", ExploredMapCheckboxLabel, ExploredMapCheckboxDescription,
				ExploredMapCheckboxVisible, ExploredMapCheckboxDisplayOrder, ExploredMapCheckboxEnabled, ExploredMapCheckboxLocked);
			yield return new LobbyBooleanOption(map, "fog", FogCheckboxLabel, FogCheckboxDescription,
				FogCheckboxVisible, FogCheckboxDisplayOrder, FogCheckboxEnabled, FogCheckboxLocked);
		}

		public override object Create(ActorInitializer init) { return new Shroud(init.Self, this); }
	}

	/// <summary>
	/// The visible cells of a shroud source, either as a list of indices into the shroud layers,
	/// or (for disks on flat maps) as one interval [start, end) of indices for each row.
	/// The data must not be modified while a source uses it, but it can be shared between players.
	/// </summary>
	public readonly struct ShroudArea
	{
		public readonly int[] Data;
		public readonly int Count;
		public readonly int FirstRow;

		public bool IsRows => FirstRow >= 0;
		public int RowCount => Count / 2;

		ShroudArea(int[] data, int count, int firstRow)
		{
			Data = data;
			Count = count;
			FirstRow = firstRow;
		}

		public static ShroudArea FromIndices(int[] indices, int count) { return new ShroudArea(indices, count, -1); }

		public static bool SupportsRows(Map map, WDist minRange)
		{
			return map.Grid.Type == MapGridType.Rectangular && map.Grid.MaximumTerrainHeight == 0 && minRange == WDist.Zero;
		}

		/// <summary>PERF: Same cells as Shroud.CellIndicesInRange, without looking at each of them.</summary>
		public static ShroudArea Disk(Map map, WPos pos, WDist range, int maxHeightDelta, ref int[] buffer)
		{
			var r = (range.Length + 1023 + 512) / 1024;
			if (r > map.Grid.MaximumTileSearchRange)
				throw new ArgumentOutOfRangeException(nameof(range),
					$"The requested range ({r}) cannot exceed the value of MaximumTileSearchRange ({map.Grid.MaximumTileSearchRange})");

			// All cells have a height of zero
			if (maxHeightDelta >= 0 && pos.Z / 512 + maxHeightDelta <= 0)
				return new ShroudArea(buffer, 0, 0);

			var projectedPos = pos - new WVec(0, pos.Z, pos.Z);
			var center = map.CellContaining(projectedPos);
			var bounds = map.Bounds;
			var width = map.MapSize.X;
			var firstRow = Math.Max(center.Y - r, bounds.Top);
			var lastRow = Math.Min(center.Y + r, bounds.Bottom - 1);
			if (lastRow < firstRow)
				return new ShroudArea(buffer, 0, 0);

			var count = 2 * (lastRow - firstRow + 1);
			if (buffer.Length < count)
				buffer = new int[2 * (2 * r + 1)];

			var i = 0;
			for (var y = firstRow; y <= lastRow; y++)
			{
				long offsetY = y - center.Y;
				long dy = 1024 * y + 512 - projectedPos.Y;
				var remaining = range.LengthSquared - dy * dy;
				var start = 0;
				var end = 0;
				if (remaining >= 0)
				{
					// Both limits apply: distance between the cells, and from the position to the center of the cell.
					var cells = (int)Math.Sqrt(r * r - offsetY * offsetY);
					var distance = (int)Math.Sqrt(remaining);
					start = Math.Max(Math.Max(center.X - cells, bounds.Left), CeilingDivide(projectedPos.X - distance - 512));
					end = Math.Min(Math.Min(center.X + cells + 1, bounds.Right), ((projectedPos.X + distance - 512) >> 10) + 1);
					if (end <= start)
						start = end = 0;
				}

				buffer[i++] = y * width + start;
				buffer[i++] = y * width + end;
			}

			return new ShroudArea(buffer, count, firstRow);
		}

		static int CeilingDivide(int value) { return (value + 1023) >> 10; }
	}

	public class Shroud : ISync, INotifyCreated, ITick
	{
		public enum SourceType : byte { PassiveVisibility, Shroud, Visibility }
		public event Action<PPos> OnShroudChanged;
		public int RevealedCells { get; private set; }

		enum ShroudCellType : byte { Shroud, Fog, Visible }
		sealed class ShroudSource
		{
			public SourceType Type;
			public ShroudArea Area;

			// Value of forgetCount when the whole area was last explored
			public int ForgetCount;
		}

		int forgetCount;

		// Visible is not a super set of Explored. IsExplored may return false even if IsVisible returns true.
		[Flags]
		public enum CellVisibility : byte { Hidden = 0x0, Explored = 0x1, Visible = 0x2 }

		readonly ShroudInfo info;
		readonly Map map;

		// Individual shroud modifier sources (type and area)
		readonly Dictionary<object, ShroudSource> sources = new();

		// Per-cell count of each source type, used to resolve the final cell type
		readonly ProjectedCellLayer<short> passiveVisibleCount;
		readonly ProjectedCellLayer<short> visibleCount;
		readonly ProjectedCellLayer<short> generatedShroudCount;
		readonly ProjectedCellLayer<bool> explored;
		readonly ProjectedCellLayer<bool> touched;
		bool anyCellTouched;

		// Per-cell cache of the resolved cell type (shroud/fog/visible)
		readonly ProjectedCellLayer<ShroudCellType> resolvedType;

		bool disabledChanged;
		[Sync]
		bool disabled;
		public bool Disabled
		{
			get => disabled;

			set
			{
				if (disabled == value)
					return;

				disabled = value;
				disabledChanged = true;
			}
		}

		bool fogEnabled;
		public bool FogEnabled => !Disabled && fogEnabled;
		public bool ExploreMapEnabled { get; private set; }

		public int Hash { get; private set; }

		// Enabled at runtime on first use
		bool shroudGenerationEnabled;
		bool passiveVisibilityEnabled;

		public Shroud(Actor self, ShroudInfo info)
		{
			this.info = info;
			map = self.World.Map;

			passiveVisibleCount = new ProjectedCellLayer<short>(map);
			visibleCount = new ProjectedCellLayer<short>(map);
			generatedShroudCount = new ProjectedCellLayer<short>(map);
			explored = new ProjectedCellLayer<bool>(map);
			touched = new ProjectedCellLayer<bool>(map);
			anyCellTouched = true;

			// Defaults to 0 = Shroud
			resolvedType = new ProjectedCellLayer<ShroudCellType>(map);
		}

		void INotifyCreated.Created(Actor self)
		{
			var gs = self.World.LobbyInfo.GlobalSettings;
			fogEnabled = gs.OptionOrDefault("fog", info.FogCheckboxEnabled);

			ExploreMapEnabled = gs.OptionOrDefault("explored", info.ExploredMapCheckboxEnabled);
			if (ExploreMapEnabled)
				self.World.AddFrameEndTask(w => ExploreAll());

			if (!fogEnabled && ExploreMapEnabled)
				RevealedCells = map.ProjectedCells.Length;
		}

		void ITick.Tick(Actor self)
		{
			if (!anyCellTouched && !disabledChanged)
				return;

			anyCellTouched = false;

			if (OnShroudChanged == null)
			{
				disabledChanged = false;
				return;
			}

			// PERF: Parts of this loop are very hot.
			// We loop over the direct index that represents the PPos in
			// the ProjectedCellLayers, converting to a PPos only if
			// it is needed (which is the uncommon case.)
			var maxIndex = touched.MaxIndex;
			for (var index = 0; index < maxIndex; index++)
			{
				// PERF: Most cells are not touched
				if (!touched[index] && !disabledChanged)
				{
					index = touched.IndexOf(true, index);
					if (index < 0)
						break;
				}

				touched[index] = false;

				var type = ShroudCellType.Shroud;

				if (explored[index])
				{
					var count = visibleCount[index];
					if (!shroudGenerationEnabled || count > 0 || generatedShroudCount[index] == 0)
					{
						if (passiveVisibilityEnabled)
							count += passiveVisibleCount[index];

						type = count > 0 ? ShroudCellType.Visible : ShroudCellType.Fog;
					}
				}

				// PERF: Most cells are unchanged
				var oldResolvedType = resolvedType[index];
				if (type != oldResolvedType || disabledChanged)
				{
					resolvedType[index] = type;
					var puv = touched.PPosFromIndex(index);
					if (map.Contains(puv))
						OnShroudChanged(puv);

					if (!disabledChanged && (fogEnabled || !ExploreMapEnabled))
					{
						if (type == ShroudCellType.Visible)
							RevealedCells++;
						else if (fogEnabled && oldResolvedType == ShroudCellType.Visible)
							RevealedCells--;
					}

					if (self.Owner.WinState == WinState.Lost)
						RevealedCells = 0;
				}
			}

			Hash = Sync.HashPlayer(self.Owner) + self.World.WorldTick;
			disabledChanged = false;
		}

		public static IEnumerable<PPos> ProjectedCellsInRange(Map map, WPos pos, WDist minRange, WDist maxRange, int maxHeightDelta = -1)
		{
			// Account for potential extra half-cell from odd-height terrain
			var r = (maxRange.Length + 1023 + 512) / 1024;
			var minLimit = minRange.LengthSquared;
			var maxLimit = maxRange.LengthSquared;

			// Project actor position into the shroud plane
			var projectedPos = pos - new WVec(0, pos.Z, pos.Z);
			var projectedCell = map.CellContaining(projectedPos);
			var projectedHeight = pos.Z / 512;

			foreach (var c in map.FindTilesInAnnulus(projectedCell, minRange.Length / 1024, r, true))
			{
				var dist = (map.CenterOfCell(c) - projectedPos).HorizontalLengthSquared;
				if (dist <= maxLimit && (dist == 0 || dist > minLimit))
				{
					var puv = (PPos)c.ToMPos(map);
					if (maxHeightDelta < 0 || map.ProjectedHeight(puv) < projectedHeight + maxHeightDelta)
						yield return puv;
				}
			}
		}

		public static IEnumerable<PPos> ProjectedCellsInRange(Map map, CPos cell, WDist range, int maxHeightDelta = -1)
		{
			return ProjectedCellsInRange(map, map.CenterOfCell(cell), WDist.Zero, range, maxHeightDelta);
		}

		/// <summary>
		/// PERF: Fills the buffer with the layer indices of ProjectedCellsInRange that are inside the visible bounds.
		/// Returns the number of indices. The buffer is replaced if it is too small.
		/// </summary>
		public static int CellIndicesInRange(Map map, WPos pos, WDist minRange, WDist maxRange, int maxHeightDelta, ref int[] buffer)
		{
			var count = 0;
			var width = map.MapSize.X;
			if (map.Grid.Type != MapGridType.Rectangular || map.Grid.MaximumTerrainHeight != 0)
			{
				foreach (var puv in ProjectedCellsInRange(map, pos, minRange, maxRange, maxHeightDelta))
				{
					if (!map.Contains(puv))
						continue;

					if (count == buffer.Length)
						Array.Resize(ref buffer, Math.Max(64, 2 * count));

					buffer[count++] = puv.V * width + puv.U;
				}

				return count;
			}

			// Same as ProjectedCellsInRange, simplified for flat rectangular maps.
			var r = (maxRange.Length + 1023 + 512) / 1024;
			var minLimit = minRange.LengthSquared;
			var maxLimit = maxRange.LengthSquared;
			var projectedPos = pos - new WVec(0, pos.Z, pos.Z);
			var center = map.CellContaining(projectedPos);
			var projectedHeight = pos.Z / 512;
			var bounds = map.Bounds;
			var tilesByDistance = map.Grid.TilesByDistance;
			if (r >= tilesByDistance.Length)
				throw new ArgumentOutOfRangeException(nameof(maxRange),
					$"The requested range ({r}) cannot exceed the value of MaximumTileSearchRange ({map.Grid.MaximumTileSearchRange})");

			for (var i = minRange.Length / 1024; i <= r; i++)
			{
				var tiles = tilesByDistance[i];
				if (buffer.Length < count + tiles.Length)
					Array.Resize(ref buffer, Math.Max(64, 2 * (count + tiles.Length)));

				foreach (var offset in tiles)
				{
					var x = center.X + offset.X;
					var y = center.Y + offset.Y;
					if (x < bounds.Left || x >= bounds.Right || y < bounds.Top || y >= bounds.Bottom)
						continue;

					long dx = 1024 * x + 512 - projectedPos.X;
					long dy = 1024 * y + 512 - projectedPos.Y;
					var dist = dx * dx + dy * dy;
					if (dist > maxLimit || (dist != 0 && dist <= minLimit))
						continue;

					if (maxHeightDelta < 0 || map.ProjectedHeight(new PPos(x, y)) < projectedHeight + maxHeightDelta)
						buffer[count++] = y * width + x;
				}
			}

			return count;
		}

		public void AddSource(object key, SourceType type, PPos[] projectedCells)
		{
			// Force cells outside the visible bounds invisible
			var indices = new int[projectedCells.Length];
			var count = 0;
			foreach (var puv in projectedCells)
				if (map.Contains(puv))
					indices[count++] = touched.Index(puv);

			SetSource(key, type, ShroudArea.FromIndices(indices, count));
		}

		/// <summary>Adds a source, or replaces the current area of this source.</summary>
		public void SetSource(object key, SourceType type, in ShroudArea area)
		{
			if (type == SourceType.PassiveVisibility && area.Count > 0)
				passiveVisibilityEnabled = true;
			else if (type == SourceType.Shroud && area.Count > 0)
				shroudGenerationEnabled = true;

			if (sources.TryGetValue(key, out var source))
			{
				// PERF: Most sources only move by one cell, so only the edges have to be updated.
				if (source.Type == type && source.Area.IsRows && area.IsRows && source.ForgetCount == forgetCount)
				{
					ReplaceRows(CountLayer(type), type != SourceType.Shroud, source.Area, area);
					source.Area = area;
					return;
				}

				ChangeCount(source, -1, false);
			}
			else
				sources.Add(key, source = new ShroudSource());

			source.Type = type;
			source.Area = area;
			source.ForgetCount = forgetCount;
			ChangeCount(source, 1, type != SourceType.Shroud);
		}

		public void RemoveSource(object key)
		{
			if (sources.Remove(key, out var source))
				ChangeCount(source, -1, false);
		}

		ProjectedCellLayer<short> CountLayer(SourceType type)
		{
			return type == SourceType.PassiveVisibility ? passiveVisibleCount
				: type == SourceType.Visibility ? visibleCount : generatedShroudCount;
		}

		void ReplaceRows(ProjectedCellLayer<short> layer, bool explore, in ShroudArea oldArea, in ShroudArea newArea)
		{
			var firstRow = Math.Min(oldArea.FirstRow, newArea.FirstRow);
			var endRow = Math.Max(oldArea.FirstRow + oldArea.RowCount, newArea.FirstRow + newArea.RowCount);
			for (var row = firstRow; row < endRow; row++)
			{
				var (oldStart, oldEnd) = GetRow(oldArea, row);
				var (newStart, newEnd) = GetRow(newArea, row);
				if (oldStart == newStart && oldEnd == newEnd)
					continue;

				ChangeCount(layer, oldStart, Math.Min(oldEnd, newStart), -1, false);
				ChangeCount(layer, Math.Max(oldStart, newEnd), oldEnd, -1, false);
				ChangeCount(layer, newStart, Math.Min(newEnd, oldStart), 1, explore);
				ChangeCount(layer, Math.Max(newStart, oldEnd), newEnd, 1, explore);
			}
		}

		static (int Start, int End) GetRow(in ShroudArea area, int row)
		{
			var i = 2 * (row - area.FirstRow);
			return i < 0 || i >= area.Count ? (0, 0) : (area.Data[i], area.Data[i + 1]);
		}

		void ChangeCount(ShroudSource source, short change, bool explore)
		{
			var layer = CountLayer(source.Type);
			var data = source.Area.Data;
			var count = source.Area.Count;
			if (source.Area.IsRows)
				for (var i = 0; i < count; i += 2)
					ChangeCount(layer, data[i], data[i + 1], change, explore);
			else
				for (var i = 0; i < count; i++)
					ChangeCount(layer, data[i], data[i] + 1, change, explore);
		}

		void ChangeCount(ProjectedCellLayer<short> layer, int start, int end, short change, bool explore)
		{
			if (start >= end)
				return;

			anyCellTouched = true;
			for (var index = start; index < end; index++)
			{
				touched[index] = true;
				layer[index] += change;
				if (explore)
					explored[index] = true;
			}
		}

		/// <summary>Hides explored cells that aren't visible, until they are explored again.</summary>
		public void ForgetProjectedCells(IEnumerable<PPos> cells)
		{
			foreach (var puv in cells)
			{
				if (!map.Contains(puv) || IsVisible(puv))
					continue;

				var index = touched.Index(puv);
				if (!explored[index])
					continue;

				explored[index] = false;
				touched[index] = true;
				anyCellTouched = true;

				// The cell may be inside a source that was added during this tick,
				// so the next update of each source must explore its whole area.
				forgetCount++;
			}
		}

		public void ExploreProjectedCells(IEnumerable<PPos> cells)
		{
			foreach (var puv in cells)
			{
				if (map.Contains(puv))
				{
					var index = touched.Index(puv);
					if (!explored[index])
					{
						touched[index] = true;
						anyCellTouched = true;
						explored[index] = true;
					}
				}
			}
		}

		public void Explore(Shroud s)
		{
			if (map.Bounds != s.map.Bounds)
				throw new ArgumentException("The map bounds of these shrouds do not match.", nameof(s));

			foreach (var puv in map.ProjectedCells)
			{
				var index = touched.Index(puv);
				if (!explored[index] && s.explored[index])
				{
					touched[index] = true;
					anyCellTouched = true;
					explored[index] = true;
				}
			}
		}

		public void ExploreAll()
		{
			foreach (var puv in map.ProjectedCells)
			{
				var index = touched.Index(puv);
				if (!explored[index])
				{
					touched[index] = true;
					anyCellTouched = true;
					explored[index] = true;
				}
			}
		}

		public void ResetExploration()
		{
			foreach (var puv in map.ProjectedCells)
			{
				var index = touched.Index(puv);
				touched[index] = true;
				explored[index] = visibleCount[index] + passiveVisibleCount[index] > 0;
			}

			anyCellTouched = true;
		}

		public bool IsExplored(WPos pos)
		{
			return IsExplored(map.ProjectedCellCovering(pos));
		}

		public bool IsExplored(CPos cell)
		{
			return IsExplored(cell.ToMPos(map));
		}

		public bool IsExplored(MPos uv)
		{
			if (!map.Contains(uv))
				return false;

			foreach (var puv in map.ProjectedCellsCovering(uv))
				if (IsExplored(puv))
					return true;

			return false;
		}

		public bool IsExplored(PPos puv)
		{
			if (Disabled)
				return map.Contains(puv);

			return resolvedType.Contains(puv) && resolvedType[puv] > ShroudCellType.Shroud;
		}

		public bool IsVisible(WPos pos)
		{
			return IsVisible(map.ProjectedCellCovering(pos));
		}

		public bool IsVisible(CPos cell)
		{
			return IsVisible(cell.ToMPos(map));
		}

		public bool IsVisible(MPos uv)
		{
			foreach (var puv in map.ProjectedCellsCovering(uv))
				if (IsVisible(puv))
					return true;

			return false;
		}

		// In internal shroud coords
		public bool IsVisible(PPos puv)
		{
			if (!FogEnabled)
				return map.Contains(puv);

			return resolvedType.Contains(puv) && resolvedType[puv] == ShroudCellType.Visible;
		}

		public bool Contains(PPos uv)
		{
			// Check that uv is inside the map area. There is nothing special
			// about explored here: any of the CellLayers would have been suitable.
			return explored.Contains(uv);
		}

		public CellVisibility GetVisibility(WPos pos)
		{
			return GetVisibility(map.ProjectedCellCovering(pos));
		}

		// PERF: Combine IsExplored and IsVisible.
		public CellVisibility GetVisibility(PPos puv)
		{
			var state = CellVisibility.Hidden;

			if (Disabled)
			{
				if (fogEnabled)
				{
					// Shroud disabled, Fog enabled
					if (resolvedType.Contains(puv))
					{
						state |= CellVisibility.Explored;

						if (resolvedType[puv] == ShroudCellType.Visible)
							state |= CellVisibility.Visible;
					}
				}
				else if (map.Contains(puv))
					state |= CellVisibility.Explored | CellVisibility.Visible;
			}
			else
			{
				if (fogEnabled)
				{
					// Shroud and Fog enabled
					if (resolvedType.Contains(puv))
					{
						var rt = resolvedType[puv];
						if (rt == ShroudCellType.Visible)
							state |= CellVisibility.Explored | CellVisibility.Visible;
						else if (rt > ShroudCellType.Shroud)
							state |= CellVisibility.Explored;
					}
				}
				else if (resolvedType.Contains(puv))
				{
					// We do not set Explored since IsExplored may return false.
					state |= CellVisibility.Visible;

					if (resolvedType[puv] > ShroudCellType.Shroud)
						state |= CellVisibility.Explored;
				}
			}

			return state;
		}
	}
}
