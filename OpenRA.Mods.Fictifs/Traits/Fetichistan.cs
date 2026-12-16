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

	[Desc("Pouvoir instantané « Secret bancaire » (Fétichistan) : le FIRO vide une partie des comptes",
		"de l'ennemi le plus riche encore en jeu et verse la somme au propriétaire.")]
	public class SecretBancairePowerInfo : SupportPowerInfo
	{
		[Desc("Part de l'argent de la victime (argent + minerai stocké) volée, en pour cent.")]
		public readonly int Percent = 10;

		[Desc("Somme volée au plus.")]
		public readonly int Maximum = 3000;

		[Desc("Message pour le voleur ; {0} = somme, {1} = nom de la victime.")]
		public readonly string StolenTextNotification = "Secret bancaire : le FIRO a détourné {0} $ des comptes de {1}.";

		[Desc("Message pour la victime ; {0} = somme.")]
		public readonly string VictimTextNotification = "Vos comptes ont été piratés : {0} $ ont disparu dans un paradis fiscal.";

		public override object Create(ActorInitializer init) { return new SecretBancairePower(init.Self, this); }
	}

	public class SecretBancairePower : SupportPower
	{
		readonly SecretBancairePowerInfo info;

		public SecretBancairePower(Actor self, SecretBancairePowerInfo info)
			: base(self, info)
		{
			this.info = info;
		}

		public override void SelectTarget(Actor self, string order, SupportPowerManager manager)
		{
			self.World.IssueOrder(new Order(order, manager.Self, false));
		}

		public override void Activate(Actor self, Order order, SupportPowerManager manager)
		{
			base.Activate(self, order, manager);
			PlayLaunchSounds();

			var victime = self.World.Players
				.Where(p => !p.NonCombatant && p.WinState == WinState.Undefined && self.Owner.RelationshipWith(p) == PlayerRelationship.Enemy)
				.Select(p => (Joueur: p, Res: p.PlayerActor.TraitOrDefault<PlayerResources>()))
				.Where(v => v.Res != null)
				.OrderByDescending(v => v.Res.Cash + v.Res.Resources)
				.ThenBy(v => v.Joueur.ClientIndex)
				.FirstOrDefault();

			if (victime.Res == null)
				return;

			var somme = Math.Min(info.Maximum, (victime.Res.Cash + victime.Res.Resources) * info.Percent / 100);
			var pris = -victime.Res.ChangeCash(-somme);
			if (pris <= 0)
				return;

			self.Owner.PlayerActor.Trait<PlayerResources>().GiveCash(pris);
			if (self.Owner.IsAlliedWith(self.World.RenderPlayer))
				self.World.AddFrameEndTask(w => w.Add(new FloatingText(self.CenterPosition, self.Owner.Color,
					FloatingText.FormatCashTick(pris), 30)));

			TextNotificationsManager.AddTransientLine(string.Format(info.StolenTextNotification, pris, victime.Joueur.PlayerName), self.Owner);
			TextNotificationsManager.AddTransientLine(string.Format(info.VictimTextNotification, pris), victime.Joueur);
		}
	}

	[Desc("Pouvoir instantané « Réseau FIRO » (Fétichistan) : pendant Duration, le propriétaire voit autour",
		"de chaque unité ennemie (bâtiments exclus), où qu'elle soit sur la carte.")]
	public class ReseauFiroPowerInfo : SupportPowerInfo
	{
		[Desc("Durée, en ticks.")]
		public readonly int Duration = 750;

		[Desc("Rayon de vision autour de chaque unité ennemie.")]
		public readonly WDist Range = WDist.FromCells(2);

		public override object Create(ActorInitializer init) { return new ReseauFiroPower(init.Self, this); }
	}

	public class ReseauFiroPower : SupportPower, ITick, INotifyRemovedFromWorld
	{
		// Une clé par unité : Shroud indexe ses sources par objet, et l'acteur lui-même sert déjà
		// de clé à sa propre vision (RevealsShroud) chez son propriétaire.
		sealed class Source { }

		readonly ReseauFiroPowerInfo info;
		readonly Dictionary<Actor, Source> sources = new();
		int remaining;

		public ReseauFiroPower(Actor self, ReseauFiroPowerInfo info)
			: base(self, info)
		{
			this.info = info;
		}

		public override void SelectTarget(Actor self, string order, SupportPowerManager manager)
		{
			self.World.IssueOrder(new Order(order, manager.Self, false));
		}

		public override void Activate(Actor self, Order order, SupportPowerManager manager)
		{
			base.Activate(self, order, manager);
			PlayLaunchSounds();
			remaining = info.Duration;
			UpdateVision(self);
		}

		public static bool UniteEnnemie(Actor self, Actor a)
		{
			return a.IsInWorld && !a.IsDead && a.OccupiesSpace != null && !a.Info.HasTraitInfo<BuildingInfo>()
				&& (a.Info.HasTraitInfo<MobileInfo>() || a.Info.HasTraitInfo<AircraftInfo>())
				&& self.Owner.RelationshipWith(a.Owner) == PlayerRelationship.Enemy;
		}

		void UpdateVision(Actor self)
		{
			ClearVision(self);
			var shroud = self.Owner.Shroud;
			foreach (var a in self.World.Actors.Where(a => UniteEnnemie(self, a)))
			{
				var cells = Shroud.ProjectedCellsInRange(self.World.Map, a.CenterPosition, WDist.Zero, info.Range).ToArray();
				var cle = new Source();
				shroud.AddSource(cle, Shroud.SourceType.Visibility, cells);
				sources[a] = cle;
			}
		}

		void ClearVision(Actor self)
		{
			var shroud = self.Owner.Shroud;
			foreach (var cle in sources.Values)
				shroud.RemoveSource(cle);

			sources.Clear();
		}

		void ITick.Tick(Actor self)
		{
			if (remaining <= 0)
				return;

			if (--remaining == 0)
			{
				ClearVision(self);
				return;
			}

			if (remaining % 5 == 0)
				UpdateVision(self);
		}

		void INotifyRemovedFromWorld.RemovedFromWorld(Actor self)
		{
			remaining = 0;
			ClearVision(self);
		}
	}
}
