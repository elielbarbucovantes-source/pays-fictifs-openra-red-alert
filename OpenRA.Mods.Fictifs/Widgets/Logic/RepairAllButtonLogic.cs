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
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Widgets;
using OpenRA.Traits;
using OpenRA.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets.Logic
{
	// Bouton « Réparer tout » de la barre latérale : lance la réparation de tous
	// les bâtiments endommagés du joueur, comme un clic sur chacun.
	public class RepairAllButtonLogic : ChromeLogic
	{
		// Un ordre met un moment à s'appliquer en multijoueur : sans ce délai, un
		// double-clic renverrait l'ordre et arrêterait aussitôt les réparations.
		const int DelaiRenvoi = 75;
		readonly Dictionary<Actor, int> ordonnes = new();

		[ObjectCreator.UseCtor]
		public RepairAllButtonLogic(Widget widget, World world)
		{
			if (widget is not ButtonWidget button)
				return;

			button.IsDisabled = () => !Candidats(world).Any(c => !DejaOrdonne(world, c.Actor));
			button.OnClick = () =>
			{
				var player = world.LocalPlayer;
				if (player == null)
					return;

				foreach (var (actor, _) in Candidats(world).ToList())
				{
					if (DejaOrdonne(world, actor))
						continue;

					ordonnes[actor] = world.WorldTick;
					world.IssueOrder(new Order("RepairBuilding", player.PlayerActor, Target.FromActor(actor), false));
				}
			};
		}

		bool DejaOrdonne(World world, Actor actor)
		{
			return ordonnes.TryGetValue(actor, out var tick) && world.WorldTick - tick < DelaiRenvoi;
		}

		static IEnumerable<(Actor Actor, RepairableBuilding Repair)> Candidats(World world)
		{
			var player = world.LocalPlayer;
			if (player == null)
				yield break;

			foreach (var tp in world.ActorsWithTrait<RepairableBuilding>())
			{
				var actor = tp.Actor;
				if (actor.IsDead || !actor.IsInWorld || actor.Owner != player)
					continue;

				if (actor.GetDamageState() == DamageState.Undamaged)
					continue;

				if (tp.Trait.IsTraitDisabled || tp.Trait.Repairers.Contains(player))
					continue;

				yield return (actor, tp.Trait);
			}
		}
	}
}
