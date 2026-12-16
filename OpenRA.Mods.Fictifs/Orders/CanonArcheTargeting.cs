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
using OpenRA.Mods.Common.Graphics;
using OpenRA.Mods.Fictifs.Traits;
using OpenRA.Orders;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Orders
{
	// Désignation d'une cible pour un canon de la Semelle céleste (ou les 4) depuis son panneau :
	// clic gauche sur une unité ou un point, dans la portée de l'arme (cercle affiché).
	// Clic droit : annuler. Maj : garder le mode pour désigner d'autres cibles.
	public class CanonArcheTargeting : IOrderGenerator
	{
		readonly Actor arche;
		readonly CanonsArche canons;
		readonly uint canon;

		public CanonArcheTargeting(Actor arche, CanonsArche canons, uint canon)
		{
			this.arche = arche;
			this.canons = canons;
			this.canon = canon;
		}

		public Actor Arche => arche;
		public uint Canon => canon;

		CanonsArche.Canon Reference => canon == CanonsArche.Tous ? canons.Canons.FirstOrDefault()
			: canon < canons.Canons.Count ? canons.Canons[(int)canon] : null;

		Target CibleSous(World world, CPos cell, int2 worldPixel)
		{
			var actor = world.ScreenMap.ActorsAtMouse(worldPixel)
				.Select(a => a.Actor)
				.FirstOrDefault(a => a.Owner != arche.Owner && a.CanBeViewedByPlayer(arche.Owner)
					&& !world.FogObscures(a) && a.Info.HasTraitInfo<ITargetableInfo>());

			if (actor != null)
				return Target.FromActor(actor);

			return world.Map.Contains(cell) ? Target.FromCell(world, cell) : Target.Invalid;
		}

		bool Possible(World world, in Target t)
		{
			var c = Reference;
			return c != null && t.Type != TargetType.Invalid && canons.Valide(t, c, canons.PorteeMax(c));
		}

		IEnumerable<Order> IOrderGenerator.Order(World world, CPos cell, int2 worldPixel, MouseInput mi)
		{
			if (mi.Button == MouseButton.Right && mi.Event == MouseInputEvent.Down)
			{
				world.CancelInputMode();
				yield break;
			}

			if (mi.Button != MouseButton.Left || mi.Event != MouseInputEvent.Down)
				yield break;

			var t = CibleSous(world, cell, worldPixel);
			if (!Possible(world, t))
				yield break;

			yield return new Order(CanonsArche.OrderCible, arche, t, false) { ExtraData = canon };

			if (!mi.Modifiers.HasModifier(Modifiers.Shift))
				world.CancelInputMode();
		}

		void IOrderGenerator.Tick(World world)
		{
			if (arche.IsDead || !arche.IsInWorld || arche.Owner != world.LocalPlayer)
				world.CancelInputMode();
		}

		void IOrderGenerator.SelectionChanged(World world, IEnumerable<Actor> selected) { }

		IEnumerable<IRenderable> IOrderGenerator.Render(WorldRenderer wr, World world) { yield break; }

		IEnumerable<IRenderable> IOrderGenerator.RenderAboveShroud(WorldRenderer wr, World world) { yield break; }

		IEnumerable<IRenderable> IOrderGenerator.RenderAnnotations(WorldRenderer wr, World world)
		{
			var c = Reference;
			if (c == null || arche.IsDead || !arche.IsInWorld)
				yield break;

			var centre = arche.CenterPosition - new WVec(0, 0, arche.CenterPosition.Z - world.Map.CenterOfCell(arche.Location).Z);
			yield return new RangeCircleAnnotationRenderable(centre, canons.PorteeMax(c), 0,
				Color.FromArgb(200, 255, 80, 60), 1, Color.FromArgb(96, 0, 0, 0), 3);
			yield return new RangeCircleAnnotationRenderable(centre, canons.Info.AutoRange, 0,
				Color.FromArgb(120, 255, 200, 60), 1, Color.FromArgb(64, 0, 0, 0), 3);
		}

		string IOrderGenerator.GetCursor(World world, CPos cell, int2 worldPixel, MouseInput mi)
		{
			return Possible(world, CibleSous(world, cell, worldPixel)) ? "attack" : "generic-blocked";
		}

		bool IOrderGenerator.HandleKeyPress(KeyInput e) { return false; }

		void IOrderGenerator.Deactivate() { }
	}
}
