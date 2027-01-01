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

using OpenRA.Mods.Common.Widgets;
using OpenRA.Mods.Fictifs.Traits;
using OpenRA.Primitives;
using OpenRA.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets.Logic
{
	// Compteur « Unités : 87 / 100 » à gauche de l'argent, seulement avec l'option « Limite de 100 unités ».
	public class LimiteUnitesLogic : ChromeLogic
	{
		[ObjectCreator.UseCtor]
		public LimiteUnitesLogic(Widget widget, World world)
		{
			var limite = world.WorldActor.TraitOrDefault<LimiteUnites>();
			var label = (LabelWidget)widget;
			label.IsVisible = () => limite != null && limite.Active && world.LocalPlayer != null && !world.LocalPlayer.Spectating;
			label.GetText = () => $"Unités : {limite.Unites(world.LocalPlayer)} / {limite.Info.Limite}";
			label.GetColor = () => limite.Unites(world.LocalPlayer) >= limite.Info.Limite ? Color.Orange : Color.White;
		}
	}
}
