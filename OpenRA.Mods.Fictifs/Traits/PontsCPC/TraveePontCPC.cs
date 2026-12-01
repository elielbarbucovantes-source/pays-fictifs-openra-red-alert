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

using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	public enum NiveauPont { Simple, Ferroviaire, Fortifie }

	// Sens de la travée : true = nord-sud, false = est-ouest.
	public class SensPontInit : ValueActorInit<bool>, ISingleInstanceInit
	{
		public SensPontInit(bool nordSud)
			: base(nordSud) { }
	}

	[Desc("A bridge segment built by the CPC engineer. Registers its cell in " + nameof(ReseauPontsCPC) + " (the cell is a bridge",
		"while the segment stands) and can be upgraded into another actor type.")]
	public class TraveePontCPCInfo : TraitInfo, Requires<HealthInfo>
	{
		public readonly NiveauPont Niveau = NiveauPont.Simple;

		[ActorReference]
		[Desc("Segment type this one becomes when upgraded to a railway bridge.")]
		public readonly string Ferroviaire = null;

		[ActorReference]
		[Desc("Segment types this one becomes when upgraded to a fortified bridge, alternated along the bridge.")]
		public readonly string[] Fortifie = System.Array.Empty<string>();

		[GrantedConditionReference]
		[Desc("Condition granted to a north-south segment.")]
		public readonly string ConditionNordSud = "pont-ns";

		[GrantedConditionReference]
		[Desc("Condition granted to an east-west segment.")]
		public readonly string ConditionEstOuest = "pont-ew";

		public override object Create(ActorInitializer init) { return new TraveePontCPC(init, this); }
	}

	public class TraveePontCPC : INotifyCreated, INotifyAddedToWorld, INotifyRemovedFromWorld, INotifyDamage
	{
		public readonly TraveePontCPCInfo Info;
		public readonly Actor Self;
		public readonly bool NordSud;
		readonly ReseauPontsCPC reseau;
		CPos cell;

		// Pour attribuer la noyade des unités à celui qui a détruit le pont.
		internal Actor DernierAttaquant;

		public TraveePontCPC(ActorInitializer init, TraveePontCPCInfo info)
		{
			Info = info;
			Self = init.Self;
			NordSud = init.GetValue<SensPontInit, bool>(info, true);
			reseau = Self.World.WorldActor.Trait<ReseauPontsCPC>();
		}

		void INotifyCreated.Created(Actor self)
		{
			var condition = NordSud ? Info.ConditionNordSud : Info.ConditionEstOuest;
			if (!string.IsNullOrEmpty(condition))
				self.GrantCondition(condition);
		}

		void INotifyAddedToWorld.AddedToWorld(Actor self)
		{
			cell = self.Location;
			reseau.Ajouter(cell, this);
		}

		void INotifyRemovedFromWorld.RemovedFromWorld(Actor self)
		{
			reseau.Retirer(cell, this);
		}

		void INotifyDamage.Damaged(Actor self, AttackInfo e)
		{
			if (e.Attacker != null && e.Attacker != self)
				DernierAttaquant = e.Attacker;
		}

		public bool PeutAmeliorer(NiveauPont niveau)
		{
			if (Info.Niveau != NiveauPont.Simple || Self.IsDead)
				return false;

			return niveau == NiveauPont.Ferroviaire ? Info.Ferroviaire != null
				: niveau == NiveauPont.Fortifie && Info.Fortifie.Length > 0;
		}

		/// <summary>Remplace la travée par sa version améliorée (même case, même sens, même état).</summary>
		public void Ameliorer(NiveauPont niveau)
		{
			if (!PeutAmeliorer(niveau))
				return;

			var type = niveau == NiveauPont.Ferroviaire ? Info.Ferroviaire
				: Info.Fortifie[(((cell.X + cell.Y) % Info.Fortifie.Length) + Info.Fortifie.Length) % Info.Fortifie.Length];

			var health = Self.Trait<IHealth>();
			var pourcent = System.Math.Max(1, (int)(100L * health.HP / health.MaxHP));
			var self = Self;
			self.World.AddFrameEndTask(w =>
			{
				if (self.IsDead || !self.IsInWorld)
					return;

				// La nouvelle travée est en place avant que l'ancienne parte : le terrain reste un pont.
				w.CreateActor(type, new TypeDictionary
				{
					new LocationInit(cell),
					new OwnerInit(self.Owner),
					new SensPontInit(NordSud),
					new HealthInit(pourcent),
				});

				self.Dispose();
			});
		}
	}
}
