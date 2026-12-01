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
using OpenRA.Graphics;
using OpenRA.Mods.Common.Graphics;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Traits.Render;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits.Render
{
	// Comme WithWallSpriteBody (16 images selon les voisins : nord 1, est 2, sud 4, ouest 8), mais les
	// voisins sont cherchés parmi tous les bâtiments de la case, y compris ceux qu'on traverse et sur
	// lesquels on s'arrête (empreinte « = ») : la voie posée sur un pont ferroviaire CPC se raccorde
	// ainsi aux voies de la rive.
	[Desc("Like WithWallSpriteBody, but also connects to buildings whose footprint is passable ('='),",
		"e.g. the railway bridge segments of the CPC engineer.")]
	public class WithRailSpriteBodyInfo : WithSpriteBodyInfo, Requires<BuildingInfo>
	{
		[Desc("Connection type: connects to neighbours with the same type.")]
		public readonly string Type = "rail";

		public override object Create(ActorInitializer init) { return new WithRailSpriteBody(init, this); }

		public override IEnumerable<IActorPreview> RenderPreviewSprites(ActorPreviewInitializer init, string image, int facings, PaletteReference p)
		{
			if (!EnabledByDefault)
				yield break;

			var adjacent = 0;
			var location = init.GetOrDefault<LocationInit>();
			var voisins = init.GetOrDefault<RuntimeNeighbourInit>();
			if (location != null && voisins != null)
			{
				foreach (var kv in voisins.Value)
				{
					var relie = kv.Value.Any(n => init.World.Map.Rules.Actors.TryGetValue(n, out var a)
						&& a.TraitInfos<WithRailSpriteBodyInfo>().Any(r => r.Type == Type));

					if (relie)
						adjacent |= WithRailSpriteBody.Masque(kv.Key - location.Value);
				}
			}

			var anim = new Animation(init.World, image);
			anim.PlayFetchIndex(RenderSprites.NormalizeSequence(anim, init.GetDamageState(), Sequence), () => adjacent);
			yield return new SpriteActorPreview(anim, () => WVec.Zero, () => 0, p);
		}
	}

	public class WithRailSpriteBody : WithSpriteBody, INotifyRemovedFromWorld, IWallConnector, ITick
	{
		readonly WithRailSpriteBodyInfo info;
		BuildingInfluence influence;
		int adjacent;
		bool dirty = true;

		public WithRailSpriteBody(ActorInitializer init, WithRailSpriteBodyInfo info)
			: base(init, info)
		{
			this.info = info;
		}

		// Bit du voisin situé en « dir » par rapport à la case.
		public static int Masque(CVec dir)
		{
			if (dir == new CVec(0, -1))
				return 1;
			if (dir == new CVec(1, 0))
				return 2;
			if (dir == new CVec(0, 1))
				return 4;
			if (dir == new CVec(-1, 0))
				return 8;

			return 0;
		}

		IEnumerable<Actor> ActeursEn(Actor self, CPos cell)
		{
			influence ??= self.World.WorldActor.Trait<BuildingInfluence>();
			return influence.GetBuildingsAt(cell).Concat(self.World.ActorMap.GetActorsAt(cell))
				.Where(a => a != self && !a.IsDead)
				.Distinct();
		}

		IEnumerable<Actor> Voisins(Actor self)
		{
			return CVec.Directions.SelectMany(dir => ActeursEn(self, self.Location + dir)).Distinct();
		}

		bool IWallConnector.AdjacentWallCanConnect(Actor self, CPos wallLocation, string wallType, out CVec facing)
		{
			facing = wallLocation - self.Location;
			return !IsTraitDisabled && info.Type == wallType && Math.Abs(facing.X) + Math.Abs(facing.Y) == 1;
		}

		void IWallConnector.SetDirty() { dirty = true; }

		protected override void DamageStateChanged(Actor self)
		{
			if (IsTraitDisabled)
				return;

			DefaultAnimation.PlayFetchIndex(NormalizeSequence(self, Info.Sequence), () => adjacent);
		}

		void ITick.Tick(Actor self)
		{
			if (!dirty)
				return;

			adjacent = 0;
			foreach (var dir in CVec.Directions)
			{
				var relie = ActeursEn(self, self.Location + dir)
					.Any(a => a.TraitsImplementing<IWallConnector>().Any(c => c.AdjacentWallCanConnect(a, self.Location, info.Type, out _)));

				if (relie)
					adjacent |= Masque(dir);
			}

			dirty = false;
		}

		protected override void TraitEnabled(Actor self)
		{
			base.TraitEnabled(self);
			dirty = true;
			DefaultAnimation.PlayFetchIndex(NormalizeSequence(self, Info.Sequence), () => adjacent);
			MettreAJourVoisins(self);

			// Première image avant le rendu (aperçus sous le brouillard).
			self.World.AddFrameEndTask(_ => DefaultAnimation.Tick());
		}

		protected override void TraitDisabled(Actor self)
		{
			base.TraitDisabled(self);
			MettreAJourVoisins(self);
		}

		void MettreAJourVoisins(Actor self)
		{
			foreach (var a in Voisins(self).ToList())
				foreach (var wc in a.TraitsImplementing<IWallConnector>())
					wc.SetDirty();
		}

		void INotifyRemovedFromWorld.RemovedFromWorld(Actor self)
		{
			MettreAJourVoisins(self);
		}
	}
}
