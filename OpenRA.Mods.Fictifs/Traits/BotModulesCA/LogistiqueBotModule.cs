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
using OpenRA.Mods.Fictifs.Traits.BotModules.Squads;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Logistique (Desperate AI) : l'IA protège ses lignes de ravitaillement.
	//  - Convois : récolteurs, transports chargés (terre, mer, air), trains, VCM en route, et les types
	//    de ConvoiTypes (Semelle céleste…).
	//  - Menace : ennemis armés vus près d'un convoi, capables de le viser.
	//  - Réponse adaptée au milieu :
	//      * au sol : l'escouade de protection (unités de la base, réserve mobile) part sur l'agresseur ;
	//      * en mer : l'escadre au repos la plus proche attaque l'agresseur ;
	//      * appui aérien : une escadrille d'attaque au repos frappe l'agresseur au sol ou en mer, et les
	//        chasseurs l'agresseur aérien (chacun dans son rôle : pas de chasseur contre un char).
	//  - Un récolteur trop menacé et abîmé rentre décharger à la raffinerie au lieu de mourir.
	//  - Zones dangereuses : les lieux d'attaque récents sont signalés aux escouades de protection.
	[TraitLocation(SystemActors.Player)]
	[Desc("AI logistics: protects harvesters, loaded transports, trains and other convoys with the right forces.")]
	public class LogistiqueBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two checks.")]
		public readonly int ScanInterval = 40;

		[Desc("Enemies this close to a convoy threaten it (cells).")]
		public readonly int RayonMenace = 7;

		[ActorReference]
		[Desc("Other actor types protected as convoys.")]
		public readonly HashSet<string> ConvoiTypes = new();

		[Desc("Ticks between two responses for the same convoy.")]
		public readonly int DelaiReponse = 150;

		[Desc("A threatened harvester below this health percent returns to its refinery.")]
		public readonly int PvRetraitRecolteur = 60;

		public override object Create(ActorInitializer init) { return new LogistiqueBotModule(init.Self, this); }
	}

	public class LogistiqueBotModule : ConditionalTrait<LogistiqueBotModuleInfo>, IBotTick
	{
		static readonly BitSet<TargetableType> CiblesAir = new("AirborneActor");

		readonly World world;
		readonly Player player;
		readonly Dictionary<Actor, int> derniereReponse = new();
		SquadManagerBotModuleCA squads;
		int ticks;

		public int Alertes { get; private set; }
		public int ReponsesSol { get; private set; }
		public int ReponsesMer { get; private set; }
		public int ReponsesAir { get; private set; }
		public int Retraits { get; private set; }

		public LogistiqueBotModule(Actor self, LogistiqueBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Logistique", () => BotTickProtege(bot));
		}

		bool EstConvoi(Actor a)
		{
			if (a.Info.HasTraitInfo<HarvesterInfo>() || Info.ConvoiTypes.Contains(a.Info.Name))
				return true;

			if (a.Info.HasTraitInfo<RailCarInfo>())
				return true;

			// Transport chargé (pas un bâtiment) ou VCM qui roule.
			var cargo = a.TraitOrDefault<Cargo>();
			if (cargo != null && !a.Info.HasTraitInfo<BuildingInfo>() && cargo.PassengerCount > 0)
				return true;

			return !a.IsIdle && a.Info.HasTraitInfo<TransformsInfo>() && a.Info.HasTraitInfo<MobileInfo>()
				&& a.Info.TraitInfos<TransformsInfo>().Any(t => world.Map.Rules.Actors.TryGetValue(t.IntoActor, out var into) && into.HasTraitInfo<BaseProviderInfo>());
		}

		void BotTickProtege(IBot bot)
		{
			if (IsTraitDisabled || --ticks > 0)
				return;

			ticks = Info.ScanInterval;
			if (squads == null || squads.IsTraitDisabled)
				squads = player.PlayerActor.TraitsImplementing<SquadManagerBotModuleCA>().FirstOrDefault(m => !m.IsTraitDisabled);

			if (squads == null)
				return;

			foreach (var k in derniereReponse.Keys.Where(k => k.IsDead || !k.IsInWorld).ToList())
				derniereReponse.Remove(k);

			var convois = world.Actors.Where(a => a.Owner == player && !a.IsDead && a.IsInWorld && EstConvoi(a)).ToList();
			foreach (var c in convois)
			{
				if (derniereReponse.TryGetValue(c, out var t) && world.WorldTick < t + Info.DelaiReponse)
					continue;

				var agresseur = Agresseur(c);
				if (agresseur == null)
					continue;

				derniereReponse[c] = world.WorldTick;
				Alertes++;
				Repondre(bot, c, agresseur);
			}
		}

		// L'ennemi armé vu le plus dangereux (le plus cher) près du convoi, capable de le viser.
		Actor Agresseur(Actor convoi)
		{
			var types = convoi.GetEnabledTargetTypes();
			return world.FindActorsInCircle(convoi.CenterPosition, WDist.FromCells(Info.RayonMenace))
				.Where(a => !a.IsDead && a.IsInWorld && player.RelationshipWith(a.Owner) == PlayerRelationship.Enemy
					&& AIUtilsCA.Connu(player, a) && a.Info.HasTraitInfo<AttackBaseInfo>()
					&& a.Info.TraitInfos<ArmamentInfo>().Any(ar => ar.WeaponInfo != null && ar.WeaponInfo.IsValidTarget(types)))
				.OrderByDescending(a => a.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0)
				.FirstOrDefault();
		}

		void Repondre(IBot bot, Actor convoi, Actor agresseur)
		{
			var enMer = world.Map.GetTerrainInfo(convoi.Location).Type == "Water";
			var agresseurAerien = agresseur.Info.HasTraitInfo<AircraftInfo>();
			var agresseurEnMer = world.Map.GetTerrainInfo(agresseur.Location).Type == "Water";

			// Récolteur abîmé : il rentre décharger (et se mettre à l'abri des défenses).
			var harv = convoi.TraitOrDefault<Harvester>();
			var sante = convoi.TraitOrDefault<IHealth>();
			if (harv != null && sante != null && sante.HP * 100 < sante.MaxHP * Info.PvRetraitRecolteur)
			{
				var raffinerie = world.ActorsHavingTrait<IAcceptResources>()
					.Where(r => r.Owner == player && !r.IsDead && r.IsInWorld)
					.ClosestTo(convoi.CenterPosition);
				if (raffinerie != null)
				{
					bot.QueueOrder(new Order("Deliver", convoi, Target.FromActor(raffinerie), false));
					Retraits++;
				}
			}

			// Au sol : la protection de la base (comme si le convoi était un bâtiment attaqué).
			if (!enMer && !agresseurAerien && !agresseurEnMer)
			{
				squads.ProtectOwn(bot, agresseur);
				ReponsesSol++;
			}

			// En mer : l'escadre au repos la plus proche.
			if (enMer || agresseurEnMer)
			{
				var escadre = squads.Squads.Where(s => s.Type == SquadCAType.Naval && s.IsValid
						&& s.FuzzyStateMachine.CurrentState is NavyUnitsIdleState && s.GetLeader() != null)
					.OrderBy(s => (s.GetLeader().Location - convoi.Location).LengthSquared)
					.FirstOrDefault();
				if (escadre != null)
				{
					escadre.TargetActor = agresseur;
					escadre.FuzzyStateMachine.ChangeState(escadre, new NavyUnitsAttackMoveStateCA(), true);
					bot.QueueOrder(new Order("AttackMove", null, Target.FromCell(world, agresseur.Location), false, groupedActors: escadre.Units.ToArray()));
					ReponsesMer++;
				}
			}

			// Appui aérien : chacun dans son rôle.
			var doctrine = DoctrineBotModule.Pour(player);
			var escadrille = squads.Squads.Where(s => s.Type == SquadCAType.Air && s.IsValid
					&& s.FuzzyStateMachine.CurrentState is AirIdleStateCA
					&& (doctrine == null || doctrine.EstChasse(s) == agresseurAerien)
					&& s.Units.Any(u => u.Info.TraitInfos<ArmamentInfo>().Any(ar => ar.WeaponInfo != null
						&& ar.WeaponInfo.IsValidTarget(agresseur.GetEnabledTargetTypes()))))
				.FirstOrDefault();
			if (escadrille != null)
			{
				escadrille.TargetActor = agresseur;
				escadrille.FuzzyStateMachine.ChangeState(escadrille, new AirAttackStateCA(), true);
				ReponsesAir++;
			}
		}
	}
}
