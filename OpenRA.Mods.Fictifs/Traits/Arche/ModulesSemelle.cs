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
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Modules de la Semelle céleste, achetés depuis son panneau : payés à la commande,
	// installés pendant InstallTime ticks tant qu'elle est posée (CanInstall sur la forme posée),
	// la pose interrompue reprend à la pose suivante. Un module installé accorde sa condition
	// (et, pour le hangar, des places d'avions en plus). Les deux formes portent ce trait :
	// TransfertArche recopie l'état de l'une à l'autre.
	[Desc("Upgrades bought from the Semelle céleste panel, installed while landed.")]
	public class ModulesSemelleInfo : TraitInfo
	{
		[FieldLoader.Require]
		[Desc("Displayed names, one per module.")]
		public readonly string[] Names = Array.Empty<string>();

		[FieldLoader.Require]
		public readonly int[] Costs = Array.Empty<int>();

		[FieldLoader.Require]
		[Desc("Installation time in ticks, while landed.")]
		public readonly int[] InstallTimes = Array.Empty<int>();

		[GrantedConditionReference]
		[FieldLoader.Require]
		[Desc("Condition granted by each installed module.")]
		public readonly string[] Conditions = Array.Empty<string>();

		[Desc("Extra aircraft slots on the carrier given by each module (0 for none).")]
		public readonly int[] ExtraAircraft = Array.Empty<int>();

		[Desc("Modules can be bought and installed on this form (the landed one).")]
		public readonly bool CanInstall = false;

		public override object Create(ActorInitializer init) { return new ModulesSemelle(init.Self, this); }
	}

	public class ModulesSemelle : INotifyCreated, ITick, IResolveOrder
	{
		public const string OrderAcheter = "AcheterModuleSemelle";

		// -1 : pas commandé ; 0..InstallTime-1 : en cours ; InstallTime : installé.
		public readonly int[] Etat;
		public readonly ModulesSemelleInfo Info;
		readonly Actor self;
		readonly int[] tokens;
		AircraftCarrier carrier;

		public ModulesSemelle(Actor self, ModulesSemelleInfo info)
		{
			this.self = self;
			Info = info;
			Etat = Enumerable.Repeat(-1, info.Names.Length).ToArray();
			tokens = Enumerable.Repeat(Actor.InvalidConditionToken, info.Names.Length).ToArray();
		}

		void INotifyCreated.Created(Actor self)
		{
			carrier = self.TraitOrDefault<AircraftCarrier>();
		}

		public bool Installe(int i) { return Etat[i] >= Info.InstallTimes[i]; }
		public bool EnCours(int i) { return Etat[i] >= 0 && !Installe(i); }
		public bool PeutAcheter(int i) { return Info.CanInstall && Etat[i] < 0; }

		public void Restaurer(int[] etat)
		{
			for (var i = 0; i < Etat.Length && i < etat.Length; i++)
			{
				Etat[i] = etat[i];
				if (Installe(i))
					Activer(i);
			}
		}

		void Activer(int i)
		{
			if (tokens[i] == Actor.InvalidConditionToken)
				tokens[i] = self.GrantCondition(Info.Conditions[i]);

			if (carrier != null && i < Info.ExtraAircraft.Length)
				carrier.ExtraCapacity += Info.ExtraAircraft[i];
		}

		void ITick.Tick(Actor self)
		{
			if (!Info.CanInstall)
				return;

			for (var i = 0; i < Etat.Length; i++)
			{
				if (!EnCours(i))
					continue;

				if (++Etat[i] >= Info.InstallTimes[i])
				{
					Activer(i);
					TextNotificationsManager.AddTransientLine($"Module installé : {Info.Names[i]}.", self.Owner);
				}
			}
		}

		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString != OrderAcheter || order.ExtraData >= Etat.Length)
				return;

			var i = (int)order.ExtraData;
			if (!PeutAcheter(i))
				return;

			if (!self.Owner.PlayerActor.Trait<PlayerResources>().TakeCash(Info.Costs[i], true))
			{
				TextNotificationsManager.AddTransientLine("Fonds insuffisants.", self.Owner);
				return;
			}

			Etat[i] = 0;
		}
	}

	// Bouclier d'énergie (module) : réserve de points qui absorbe les dégâts avant la coque,
	// se recharge après RechargeDelay ticks sans être touché.
	[Desc("Absorbs damage with a rechargeable pool before the actor's health is hit.")]
	public class BouclierEnergieInfo : ConditionalTraitInfo
	{
		public readonly int Capacite = 150000;

		[Desc("Ticks without damage before recharging.")]
		public readonly int RechargeDelay = 250;

		[Desc("Points recharged per tick.")]
		public readonly int RechargeRate = 300;

		public readonly Color Color = Color.FromArgb(80, 170, 255);

		public override object Create(ActorInitializer init) { return new BouclierEnergie(this); }
	}

	public class BouclierEnergie : ConditionalTrait<BouclierEnergieInfo>, IDamageModifier, ITick, ISelectionBar
	{
		[Sync]
		int reserve;

		int calme;

		public BouclierEnergie(BouclierEnergieInfo info)
			: base(info) { }

		public int Reserve => reserve;

		// Transformation (posée / en vol) : le bouclier garde sa charge.
		public void Fixer(int valeur)
		{
			if (!IsTraitDisabled)
				reserve = Math.Min(Info.Capacite, valeur);
		}

		protected override void TraitEnabled(Actor self) { reserve = Info.Capacite; }

		protected override void TraitDisabled(Actor self) { reserve = 0; }

		int IDamageModifier.GetDamageModifier(Actor attacker, Damage damage)
		{
			// Les huttes de pont et Demolishable appellent avec damage == null.
			if (IsTraitDisabled || damage == null || damage.Value <= 0)
				return 100;

			calme = 0;
			if (reserve <= 0)
				return 100;

			var absorbe = Math.Min(reserve, damage.Value);
			reserve -= absorbe;
			return (int)((long)(damage.Value - absorbe) * 100 / damage.Value);
		}

		void ITick.Tick(Actor self)
		{
			if (IsTraitDisabled || reserve >= Info.Capacite)
				return;

			if (++calme >= Info.RechargeDelay)
				reserve = Math.Min(Info.Capacite, reserve + Info.RechargeRate);
		}

		float ISelectionBar.GetValue() { return IsTraitDisabled ? 0 : (float)reserve / Info.Capacite; }

		Color ISelectionBar.GetColor() { return Info.Color; }

		bool ISelectionBar.DisplayWhenEmpty => !IsTraitDisabled;
	}
}
