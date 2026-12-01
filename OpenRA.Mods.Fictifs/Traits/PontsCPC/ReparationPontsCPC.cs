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

using System.Linq;
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Bouton de réparation sur un pont CPC : toutes les travées reliées suivent celle qu'on a cliquée
	// (réparation lancée ou arrêtée pour tout le pont, une seule annonce). Un clic sur une unité posée
	// sur le pont (elle cache la travée) vaut un clic sur la travée en dessous.
	[TraitLocation(SystemActors.Player)]
	[Desc("The repair button on a CPC bridge segment repairs (or stops repairing) the whole bridge.",
		"Clicking a unit standing on a bridge segment repairs the segment.")]
	public class ReparationPontsCPCInfo : TraitInfo<ReparationPontsCPC> { }

	public class ReparationPontsCPC : IResolveOrder
	{
		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString != "RepairBuilding" || order.Target.Type != TargetType.Actor)
				return;

			var cible = order.Target.Actor;
			var reseau = self.World.WorldActor.TraitOrDefault<ReseauPontsCPC>();
			if (reseau == null || cible == null || cible.IsDead || !cible.IsInWorld)
				return;

			// Les IA réparent travée par travée (une bascule en chaîne contrarierait leurs ordres).
			var joueur = self.Owner;
			if (joueur.IsBot)
				return;

			var travee = cible.TraitOrDefault<TraveePontCPC>();
			if (travee == null)
			{
				// Unité sur le pont : la travée sous elle (AllyRepair ne fait rien pour une unité).
				if (cible.Info.HasTraitInfo<RepairableBuildingInfo>())
					return;

				travee = reseau.TraveeEn(cible.Location);
				if (travee == null || !travee.Self.AppearsFriendlyTo(self))
					return;

				var rb = travee.Self.TraitOrDefault<RepairableBuilding>();
				if (rb != null && !rb.Repairers.Contains(joueur) && travee.Self.GetDamageState() > DamageState.Undamaged)
					rb.RepairBuilding(travee.Self, joueur);
			}

			// Après AllyRepair (même ordre) : on recopie l'état de la travée cliquée sur tout le pont.
			var modele = travee;
			self.World.AddFrameEndTask(w =>
			{
				if (modele.Self.IsDead || !modele.Self.IsInWorld)
					return;

				var rbModele = modele.Self.TraitOrDefault<RepairableBuilding>();
				if (rbModele == null)
					return;

				var reparer = rbModele.Repairers.Contains(joueur);
				foreach (var t in reseau.PontRelie(modele.Self.Location, modele.Self.Owner).Where(t => t != modele))
				{
					var rb = t.Self.TraitOrDefault<RepairableBuilding>();
					if (rb == null || rb.IsTraitDisabled)
						continue;

					if (!reparer)
						rb.Repairers.Remove(joueur);
					else if (!rb.Repairers.Contains(joueur) && t.Self.GetDamageState() > DamageState.Undamaged
						&& rb.Repairers.Count < rb.Info.RepairBonuses.Length - 1)
						rb.Repairers.Add(joueur);
				}
			});
		}
	}
}
