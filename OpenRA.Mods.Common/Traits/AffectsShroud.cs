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
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	public abstract class AffectsShroudInfo : ConditionalTraitInfo
	{
		public readonly WDist MinRange = WDist.Zero;

		public readonly WDist Range = WDist.Zero;

		[Desc("If >= 0, prevent cells that are this much higher than the actor from being revealed.")]
		public readonly int MaxHeightDelta = -1;

		[Desc("If > 0, force visibility to be recalculated if the unit moves within a cell by more than this distance.")]
		public readonly WDist MoveRecalculationThreshold = new(256);

		[Desc("Possible values are CenterPosition (measure range from the center) and ",
			"Footprint (measure range from the footprint)")]
		public readonly VisibilityType Type = VisibilityType.Footprint;
	}

	public abstract class AffectsShroud : ConditionalTrait<AffectsShroudInfo>, ISync, INotifyAddedToWorld,
		INotifyRemovedFromWorld, INotifyMoving, INotifyCenterPositionChanged, ISleepingTick, INotifyConditionsChanged, INotifyOwnerChanged
	{
		readonly HashSet<int> footprint;

		[Sync(ChangesAreNotified = true)]
		CPos cachedLocation;

		[Sync(ChangesAreNotified = true)]
		WDist cachedRange;

		[Sync(ChangesAreNotified = true)]
		protected bool CachedTraitDisabled { get; private set; }

		WPos cachedPos;

		protected abstract void SetPlayerShroudArea(Actor self, Player player, in ShroudArea area);

		/// <summary>True if the shroud of this player is affected.</summary>
		protected abstract bool AffectsPlayer(Actor self, Player player);

		// PERF: Avoids looking for this trait in the shrouds of all the other players.
		bool[] affectedPlayers = Array.Empty<bool>();

		protected AffectsShroud(AffectsShroudInfo info)
			: base(info)
		{
			if (Info.Type == VisibilityType.Footprint)
				footprint = new HashSet<int>();
		}

		// PERF: The sources of all players share the current array until the next update replaces all of them,
		// so two arrays are enough for the whole life of the trait.
		int[] cells = Array.Empty<int>();
		int[] previousCells = Array.Empty<int>();
		ShroudArea area;

		void CalculateCells(Actor self)
		{
			(cells, previousCells) = (previousCells, cells);
			area = ShroudArea.FromIndices(cells, 0);

			var map = self.World.Map;
			var minRange = Info.MinRange;
			var maxRange = Range;
			if (maxRange <= minRange)
				return;

			if (Info.Type == VisibilityType.Footprint)
			{
				var occupiedCells = self.OccupiesSpace.OccupiedCells();
				if (occupiedCells.Length == 1)
				{
					CalculateDisk(map, map.CenterOfCell(occupiedCells[0].Cell), minRange, maxRange);
					return;
				}

				// The disks overlap, but each cell must be counted once.
				foreach (var kv in occupiedCells)
				{
					var count = Shroud.CellIndicesInRange(map, map.CenterOfCell(kv.Cell), minRange, maxRange, Info.MaxHeightDelta, ref cells);
					for (var i = 0; i < count; i++)
						footprint.Add(cells[i]);
				}

				if (cells.Length < footprint.Count)
					cells = new int[footprint.Count];

				footprint.CopyTo(cells);
				area = ShroudArea.FromIndices(cells, footprint.Count);
				footprint.Clear();
				return;
			}

			var pos = self.CenterPosition;
			if (Info.Type == VisibilityType.GroundPosition)
				pos -= new WVec(WDist.Zero, WDist.Zero, self.World.Map.DistanceAboveTerrain(pos));

			CalculateDisk(map, pos, minRange, maxRange);
		}

		void CalculateDisk(Map map, WPos pos, WDist minRange, WDist maxRange)
		{
			if (ShroudArea.SupportsRows(map, minRange))
				area = ShroudArea.Disk(map, pos, maxRange, Info.MaxHeightDelta, ref cells);
			else
			{
				var count = Shroud.CellIndicesInRange(map, pos, minRange, maxRange, Info.MaxHeightDelta, ref cells);
				area = ShroudArea.FromIndices(cells, count);
			}
		}

		protected bool Asleep { get; private set; }

		protected void Wake(Actor self)
		{
			if (!Asleep)
				return;

			Asleep = false;
			self.World.WakeTick(self, this);
		}

		/// <summary>True if Range only changes together with a condition or the owner of the actor, or if Wake is called.</summary>
		protected virtual bool RangeIsEventDriven => false;

		bool ISleepingTick.CanSleep(Actor self)
		{
			return Asleep = RangeIsEventDriven && (!self.IsInWorld || (IsTraitDisabled == CachedTraitDisabled && cachedRange == Range));
		}

		void INotifyConditionsChanged.ConditionsChanged(Actor self) { Wake(self); }

		void INotifyOwnerChanged.OnOwnerChanged(Actor self, Player oldOwner, Player newOwner) { Wake(self); }

		void INotifyCenterPositionChanged.CenterPositionChanged(Actor self, byte oldLayer, byte newLayer)
		{
			if (!self.IsInWorld)
				return;

			var centerPosition = self.CenterPosition;
			var projectedPos = centerPosition - new WVec(0, centerPosition.Z, centerPosition.Z);
			var projectedLocation = self.World.Map.CellContaining(projectedPos);
			var pos = self.CenterPosition;

			var dirty = Info.MoveRecalculationThreshold.Length > 0 && (pos - cachedPos).LengthSquared > Info.MoveRecalculationThreshold.LengthSquared;
			if (!dirty && cachedLocation == projectedLocation)
				return;

			cachedLocation = projectedLocation;
			cachedPos = pos;
			self.SyncHashChanged();

			UpdateShroudCells(self);
		}

		void ITick.Tick(Actor self)
		{
			if (!self.IsInWorld)
				return;

			var traitDisabled = IsTraitDisabled;
			var range = Range;

			if (cachedRange == range && traitDisabled == CachedTraitDisabled)
				return;

			cachedRange = range;
			CachedTraitDisabled = traitDisabled;
			self.SyncHashChanged();

			UpdateShroudCells(self);
		}

		void SetArea(Actor self)
		{
			var players = self.World.Players;
			if (affectedPlayers.Length < players.Length)
				Array.Resize(ref affectedPlayers, players.Length);

			for (var i = 0; i < players.Length; i++)
			{
				var affected = AffectsPlayer(self, players[i]);
				if (affected)
					SetPlayerShroudArea(self, players[i], area);
				else if (affectedPlayers[i])
					players[i].Shroud.RemoveSource(this);

				affectedPlayers[i] = affected;
			}
		}

		void UpdateShroudCells(Actor self)
		{
			CalculateCells(self);
			SetArea(self);
		}

		void INotifyAddedToWorld.AddedToWorld(Actor self)
		{
			var centerPosition = self.CenterPosition;
			var projectedPos = centerPosition - new WVec(0, centerPosition.Z, centerPosition.Z);
			cachedLocation = self.World.Map.CellContaining(projectedPos);
			cachedPos = centerPosition;
			CachedTraitDisabled = IsTraitDisabled;
			self.SyncHashChanged();
			Wake(self);
			CalculateCells(self);

			SetArea(self);
		}

		void INotifyRemovedFromWorld.RemovedFromWorld(Actor self)
		{
			var players = self.World.Players;
			for (var i = 0; i < affectedPlayers.Length; i++)
			{
				if (affectedPlayers[i])
					players[i].Shroud.RemoveSource(this);

				affectedPlayers[i] = false;
			}
		}

		public virtual WDist Range => CachedTraitDisabled ? WDist.Zero : Info.Range;

		void INotifyMoving.MovementTypeChanged(Actor self, MovementType type)
		{
			// Recalculate the visibility at our final stop position
			if (type == MovementType.None && self.IsInWorld)
			{
				var centerPosition = self.CenterPosition;
				var projectedPos = centerPosition - new WVec(0, centerPosition.Z, centerPosition.Z);
				var projectedLocation = self.World.Map.CellContaining(projectedPos);
				var pos = self.CenterPosition;

				cachedLocation = projectedLocation;
				cachedPos = pos;
				self.SyncHashChanged();

				UpdateShroudCells(self);
			}
		}
	}
}
