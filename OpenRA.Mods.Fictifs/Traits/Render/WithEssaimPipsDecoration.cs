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
using OpenRA.Graphics;
using OpenRA.Mods.Common.Traits.Render;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits.Render
{
	[Desc("One pip per drone slot of an " + nameof(EssaimDrones) + ": ready, recharging, in flight, lost.")]
	public class WithEssaimPipsDecorationInfo : WithDecorationBaseInfo, Requires<EssaimDronesInfo>
	{
		public readonly int2 PipStride = int2.Zero;

		[Desc("Pips per row; the next row is drawn below.")]
		public readonly int PipsPerRow = 8;

		public readonly string Image = "pips";

		[SequenceReference(nameof(Image))]
		public readonly string EmptySequence = "pip-empty";

		[SequenceReference(nameof(Image))]
		public readonly string ReadySequence = "pip-green";

		[SequenceReference(nameof(Image))]
		public readonly string ChargingSequence = "pip-yellow";

		[SequenceReference(nameof(Image))]
		public readonly string FlyingSequence = "pip-blue";

		[PaletteReference]
		public readonly string Palette = "chrome";

		public override object Create(ActorInitializer init) { return new WithEssaimPipsDecoration(init.Self, this); }
	}

	public class WithEssaimPipsDecoration : WithDecorationBase<WithEssaimPipsDecorationInfo>
	{
		readonly EssaimDrones essaim;
		readonly Animation pips;

		public WithEssaimPipsDecoration(Actor self, WithEssaimPipsDecorationInfo info)
			: base(self, info)
		{
			essaim = self.Trait<EssaimDrones>();
			pips = new Animation(self.World, info.Image);
		}

		protected override IEnumerable<IRenderable> RenderDecoration(Actor self, WorldRenderer wr, int2 screenPos)
		{
			pips.PlayRepeating(Info.EmptySequence);

			var palette = wr.Palette(Info.Palette);
			var pipSize = pips.Image.Size.XY.ToInt2();
			var pipStride = Info.PipStride != int2.Zero ? Info.PipStride : new int2(pipSize.X, 0);

			// Prêts d'abord, puis en charge, puis en vol, puis perdus (en reconstruction).
			var prets = essaim.Prets.ToArray();
			var sequences = prets.Where(p => p).Select(_ => Info.ReadySequence)
				.Concat(prets.Where(p => !p).Select(_ => Info.ChargingSequence))
				.Concat(Enumerable.Repeat(Info.FlyingSequence, essaim.EnVol))
				.ToList();

			var origine = screenPos - pipSize / 2;
			var parLigne = System.Math.Max(1, Info.PipsPerRow);
			for (var i = 0; i < essaim.Capacity; i++)
			{
				var pos = origine + pipStride * (i % parLigne) + new int2(0, (pipSize.Y + 1) * (i / parLigne));
				pips.PlayRepeating(i < sequences.Count ? sequences[i] : Info.EmptySequence);
				yield return new UISpriteRenderable(pips.Image, self.CenterPosition, pos, 0, palette);
			}
		}
	}
}
