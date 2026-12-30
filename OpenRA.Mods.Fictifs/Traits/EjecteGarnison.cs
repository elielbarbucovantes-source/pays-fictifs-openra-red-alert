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
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Remplace « Cargo: EjectOnDeath: true », qui désynchronise les parties (21/12 et 29/12) :
	// Cargo cherche les cases voisines d'un acteur déjà mort et n'en trouve aucune, SAUF si elles
	// étaient en mémoire (Cargo.CurrentAdjacentCells). Or le curseur du joueur qui sélectionne le
	// transport suffit à les y mettre : la garnison survivait chez lui et mourait chez les autres.
	// Ici, rien n'est repris de Cargo : seulement l'état du monde, le même sur tous les PC.
	[Desc("Ejects the passengers when the actor dies. Use instead of Cargo's EjectOnDeath, which desyncs.")]
	public class EjecteGarnisonInfo : TraitInfo, Requires<CargoInfo>
	{
		public override object Create(ActorInitializer init) { return new EjecteGarnison(init.Self); }
	}

	public class EjecteGarnison : INotifyDamage
	{
		readonly Cargo cargo;

		public EjecteGarnison(Actor self) { cargo = self.Trait<Cargo>(); }

		// Health prévient des dégâts avant la mort : Cargo n'a pas encore tué ses passagers.
		void INotifyDamage.Damaged(Actor self, AttackInfo e)
		{
			if (!self.IsDead || !self.IsInWorld || cargo.IsEmpty())
				return;

			var map = self.World.Map;
			var auSol = map.DistanceAboveTerrain(self.CenterPosition).Length == 0;
			var emprise = self.OccupiesSpace.OccupiedCells().Select(o => o.Cell).Append(self.Location).Distinct().ToArray();
			var cases = emprise.Concat(Util.ExpandFootprint(emprise, true)).Distinct().Where(map.Contains).ToArray();

			var passagers = new List<Actor>();
			while (!cargo.IsEmpty())
				passagers.Add(cargo.Unload(self));

			// L'un après l'autre, pour que chacun voie les places déjà prises. Sans place, il périt.
			self.World.AddFrameEndTask(w =>
			{
				foreach (var p in passagers)
				{
					if (p.IsDead)
						continue;

					var position = p.Trait<IPositionable>();
					var place = cases.Where(c => auSol && position.CanEnterCell(c, self, BlockedByActor.All))
						.Select(c => (CPos?)c).FirstOrDefault();
					if (place == null)
					{
						p.Kill(e.Attacker);
						continue;
					}

					position.SetPosition(p, place.Value);
					w.Add(p);
				}
			});
		}
	}
}
