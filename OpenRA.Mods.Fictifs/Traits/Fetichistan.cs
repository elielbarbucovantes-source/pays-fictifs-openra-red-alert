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
using System.Linq;
using OpenRA.Mods.Common.Effects;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	[Desc("Accorde une condition tant qu'un joueur allié (ou le propriétaire lui-même) d'une des factions",
		"données est encore en jeu. Fétichistan : « Paradis fiscal », +10 % sur le minerai livré.")]
	public class GrantConditionAvecAllieFactionInfo : TraitInfo
	{
		[FieldLoader.Require]
		[Desc("Factions (InternalName) qui accordent la condition.")]
		public readonly string[] Factions = Array.Empty<string>();

		[GrantedConditionReference]
		[FieldLoader.Require]
		public readonly string Condition = null;

		[Desc("Ticks entre deux vérifications.")]
		public readonly int Interval = 25;

		public override object Create(ActorInitializer init) { return new GrantConditionAvecAllieFaction(this); }
	}

	public class GrantConditionAvecAllieFaction : ITick
	{
		readonly GrantConditionAvecAllieFactionInfo info;
		int jeton = Actor.InvalidConditionToken;

		public GrantConditionAvecAllieFaction(GrantConditionAvecAllieFactionInfo info)
		{
			this.info = info;
		}

		void ITick.Tick(Actor self)
		{
			if ((self.World.WorldTick + self.ActorID) % info.Interval != 0)
				return;

			var owner = self.Owner;
			var actif = self.World.Players.Any(p => !p.NonCombatant && p.WinState != WinState.Lost
				&& info.Factions.Contains(p.Faction.InternalName) && p.IsAlliedWith(owner));

			if (actif && jeton == Actor.InvalidConditionToken)
				jeton = self.GrantCondition(info.Condition);
			else if (!actif && jeton != Actor.InvalidConditionToken)
				jeton = self.RevokeCondition(jeton);
		}
	}

	[Desc("Intérêts bancaires : verse au propriétaire un pourcentage de son argent, à intervalle régulier,",
		"avec un plafond. Banque d'Hortielle (Fétichistan).")]
	public class InteretsBancairesInfo : PausableConditionalTraitInfo
	{
		[Desc("Ticks entre deux versements.")]
		public readonly int Interval = 1500;

		[Desc("Pourcentage de l'argent du joueur (crédits et minerai) versé à chaque fois.")]
		public readonly int Percent = 2;

		[Desc("Versement maximal.")]
		public readonly int Maximum = 250;

		public readonly bool ShowTicks = true;

		public override object Create(ActorInitializer init) { return new InteretsBancaires(this); }
	}

	public class InteretsBancaires : PausableConditionalTrait<InteretsBancairesInfo>, ITick, ISync
	{
		[Sync]
		int compteur;

		public InteretsBancaires(InteretsBancairesInfo info)
			: base(info) { }

		void ITick.Tick(Actor self)
		{
			if (IsTraitDisabled || IsTraitPaused || ++compteur < Info.Interval)
				return;

			compteur = 0;
			var res = self.Owner.PlayerActor.Trait<PlayerResources>();
			var montant = Math.Min(Info.Maximum, (int)((long)(res.Cash + res.Resources) * Info.Percent / 100));
			if (montant <= 0)
				return;

			res.GiveCash(montant);
			if (Info.ShowTicks && self.Owner.IsAlliedWith(self.World.RenderPlayer))
				self.World.AddFrameEndTask(w => w.Add(new FloatingText(self.CenterPosition, self.Owner.Color,
					FloatingText.FormatCashTick(montant), 30)));
		}
	}
}
