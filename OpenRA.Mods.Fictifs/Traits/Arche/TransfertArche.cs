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
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Semelle céleste posée <-> en vol : la soute (Cargo) et les avions sur le pont
	// (AircraftCarrier) passent d'une forme à l'autre. Le Cargo du moteur transmet ses
	// passagers par RuntimeCargoInit, mais l'ancien acteur les détruit en disparaissant :
	// on vide donc la soute avant la transformation et on la remplit après.
	[Desc("Moves the Cargo passengers and the AircraftCarrier aircraft to the actor this one transforms into.")]
	public class TransfertArcheInfo : TraitInfo
	{
		public override object Create(ActorInitializer init) { return new TransfertArche(); }
	}

	public class TransfertArche : INotifyTransform
	{
		readonly List<Actor> passagers = new();
		List<(Actor Actor, int Remaining)> avions = new();
		int[] modules;
		int? bouclier;

		void INotifyTransform.BeforeTransform(Actor self) { }

		void INotifyTransform.OnTransform(Actor self)
		{
			passagers.Clear();
			var cargo = self.TraitOrDefault<Cargo>();
			if (cargo != null)
				while (!cargo.IsEmpty())
					passagers.Add(cargo.Unload(self));

			avions = self.TraitOrDefault<AircraftCarrier>()?.TakeAllStowed() ?? new List<(Actor, int)>();
			modules = self.TraitOrDefault<ModulesSemelle>()?.Etat.ToArray();
			var b = self.TraitOrDefault<BouclierEnergie>();
			bouclier = b != null && !b.IsTraitDisabled ? b.Reserve : null;
		}

		void INotifyTransform.AfterTransform(Actor toActor)
		{
			var cargo = toActor.TraitOrDefault<Cargo>();
			foreach (var p in passagers)
			{
				if (cargo != null)
					cargo.Load(toActor, p);
				else
					p.Dispose();
			}

			passagers.Clear();

			var carrier = toActor.TraitOrDefault<AircraftCarrier>();
			foreach (var (a, remaining) in avions)
			{
				if (carrier != null)
					carrier.AddStowed(a, remaining);
				else
					a.Dispose();
			}

			avions = new List<(Actor, int)>();

			// Les modules d'abord : le hangar agrandi ouvre ses places, le bouclier s'active.
			if (modules != null)
				toActor.TraitOrDefault<ModulesSemelle>()?.Restaurer(modules);

			if (bouclier.HasValue)
			{
				var reserve = bouclier.Value;
				toActor.World.AddFrameEndTask(_ => toActor.TraitOrDefault<BouclierEnergie>()?.Fixer(reserve));
			}
		}
	}

	// Ravitaillement universel : la Semelle (en vol ou posée) est ajoutée aux RearmActors de
	// tous les appareils du jeu, présents et futurs, plutôt que dans chaque fichier de pays.
	[Desc("Adds this actor to the Rearmable.RearmActors of every aircraft in the rules.")]
	public class RavitailleTousAvionsInfo : TraitInfo<RavitailleTousAvions>, IRulesetLoaded
	{
		[Desc("Also add these actor types (e.g. the other form of this actor).")]
		public readonly string[] AutresFormes = System.Array.Empty<string>();

		public void RulesetLoaded(Ruleset rules, ActorInfo ai)
		{
			var noms = new[] { ai.Name }.Concat(AutresFormes).ToArray();
			foreach (var actor in rules.Actors.Values)
			{
				if (!actor.HasTraitInfo<AircraftInfo>() || actor.HasTraitInfo<AircraftCarrierInfo>())
					continue;

				foreach (var rearmable in actor.TraitInfos<RearmableInfo>())
					foreach (var nom in noms)
						rearmable.RearmActors.Add(nom);
			}
		}
	}

	public class RavitailleTousAvions { }

	// Soute de la Semelle céleste : la touche de déploiement sert à poser / faire décoller
	// la Semelle (Transforms), pas à débarquer (bouton du panneau, ou clic sur la Semelle).
	[Desc("Cargo that does not answer the deploy key.")]
	public class CargoArcheInfo : CargoInfo
	{
		public override object Create(ActorInitializer init) { return new CargoArche(init, this); }
	}

	public class CargoArche : Cargo, IIssueDeployOrder
	{
		public CargoArche(ActorInitializer init, CargoArcheInfo info)
			: base(init, info) { }

		Order IIssueDeployOrder.IssueDeployOrder(Actor self, bool queued) { return null; }

		bool IIssueDeployOrder.CanIssueDeployOrder(Actor self, bool queued) { return false; }
	}
}
