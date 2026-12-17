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
using System.Runtime.CompilerServices;
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Fictifs.Traits.BotModules.Squads;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Coopération entre IA alliées (Desperate AI). Chaque IA garde ses forces et ses décisions ; elle
	// publie ce qu'un allié dirait à la radio et tient compte de ce que publient ses alliés :
	//  - Renseignement : les bâtiments ennemis repérés par un allié sont connus de toute l'équipe.
	//  - Répartition : chaque IA a un ennemi prioritaire (rang dans l'équipe modulo le nombre d'ennemis
	//    vivants) ; ses assauts visent d'abord celui-là : pas de doublons ni d'engagements dispersés.
	//  - Offensive conjointe : quand un allié lance un assaut, une IA dont les forces au repos valent au
	//    moins PartConjointe % de son seuil d'assaut part en même temps sur le même objectif.
	//  - Renforts : une IA dont la base est menacée (valeur ennemie vue ≥ SeuilRenfort) appelle à l'aide ;
	//    un allié non menacé envoie au plus PartRenfort % de ses forces au repos et une escadrille au repos.
	//  - Alliances : tout est recalculé à chaque passage ; un ex-allié n'est plus écouté ni aidé.
	[TraitLocation(SystemActors.Player)]
	[Desc("Cooperation between allied AIs: shared intelligence, enemy assignment, joint offensives, reinforcements.")]
	public class CooperationBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two passes.")]
		public readonly int ScanInterval = 75;

		[Desc("A published assault objective is valid this long (ticks).")]
		public readonly int DureeObjectif = 1125;

		[Desc("Join an ally's assault when the idle forces reach this percent of the own assault threshold.")]
		public readonly int PartConjointe = 50;

		[Desc("Call for help when the seen enemy value near the base reaches this.")]
		public readonly int SeuilRenfort = 2000;

		[Desc("Radius around the base buildings watched for threats (cells).")]
		public readonly int RayonBase = 14;

		[Desc("Percent of the idle forces sent to help an ally.")]
		public readonly int PartRenfort = 40;

		[Desc("A call for help is answered at most once every this many ticks.")]
		public readonly int DelaiRenfort = 1500;

		public override object Create(ActorInitializer init) { return new CooperationBotModule(init.Self, this); }
	}

	public class CooperationBotModule : ConditionalTrait<CooperationBotModuleInfo>, IBotTick
	{
		static readonly ConditionalWeakTable<World, List<CooperationBotModule>> Equipes = new();

		readonly World world;
		readonly Player player;
		readonly Dictionary<CooperationBotModule, int> renfortsEnvoyes = new();
		readonly HashSet<SquadCA> assautsConnus = new();
		SquadManagerBotModuleCA squads;
		int ticks;
		int derniereConjointe;

		public Actor Objectif { get; private set; }
		public int FinObjectif { get; private set; }
		public Actor DemandeRenfort { get; private set; }
		public int FinDemande { get; private set; }
		public Player EnnemiPrioritaire { get; private set; }

		public int Conjointes { get; private set; }
		public int RenfortsDemandes { get; private set; }
		public int RenfortsFournis { get; private set; }

		public CooperationBotModule(Actor self, CooperationBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		protected override void Created(Actor self)
		{
			Equipes.GetOrCreateValue(world).Add(this);
			base.Created(self);
		}

		static readonly ConditionalWeakTable<Player, CooperationBotModule[]> CacheModules = new();

		public static CooperationBotModule Pour(Player p)
		{
			if (p?.PlayerActor == null || p.PlayerActor.Disposed)
				return null;

			if (!CacheModules.TryGetValue(p, out var modules))
			{
				modules = p.PlayerActor.TraitsImplementing<CooperationBotModule>().ToArray();
				CacheModules.AddOrUpdate(p, modules);
			}

			foreach (var m in modules)
				if (!m.IsTraitDisabled)
					return m;

			return null;
		}

		/// <summary>Les modules actifs des IA alliées (sans soi).</summary>
		IEnumerable<CooperationBotModule> Allies()
		{
			if (!Equipes.TryGetValue(world, out var liste))
				return Enumerable.Empty<CooperationBotModule>();

			return liste.Where(m => m != this && !m.IsTraitDisabled && m.player.WinState != WinState.Lost
				&& m.player.IsAlliedWith(player) && player.IsAlliedWith(m.player));
		}

		readonly HashSet<Actor> batimentsAllies = new();

		/// <summary>Un bâtiment ennemi repéré par une IA alliée (renseignement partagé, mis à jour à chaque passage).</summary>
		public bool ConnuDesAllies(Actor a) => batimentsAllies.Contains(a);

		/// <summary>Cette cible appartient-elle à l'ennemi prioritaire de l'IA ?</summary>
		public bool EstPrioritaire(Actor a) => EnnemiPrioritaire == null || a.Owner == EnnemiPrioritaire;

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Coopération", () => BotTickProtege(bot));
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

			var allies = Allies().ToList();
			batimentsAllies.Clear();
			foreach (var allie in allies)
			{
				var r = RenseignementBotModule.Pour(allie.player);
				if (r != null)
					batimentsAllies.UnionWith(r.BatimentsConnus.Where(b => !b.IsDead && player.RelationshipWith(b.Owner) == PlayerRelationship.Enemy));
			}

			Repartir(allies);
			Publier();
			Rejoindre(bot, allies);
			Secourir(bot, allies);
		}

		// Ennemi prioritaire : rang de l'IA parmi ses alliés coopérants, modulo les ennemis vivants.
		void Repartir(List<CooperationBotModule> allies)
		{
			var ennemis = world.Players.Where(p => !p.NonCombatant && !p.Spectating && p.InternalName != "Creeps"
					&& player.RelationshipWith(p) == PlayerRelationship.Enemy && p.WinState != WinState.Lost)
				.OrderBy(p => p.ClientIndex).ThenBy(p => p.PlayerName)
				.ToList();
			if (ennemis.Count == 0 || allies.Count == 0)
			{
				EnnemiPrioritaire = null;
				return;
			}

			var equipe = allies.Select(m => m.player).Append(player).OrderBy(p => p.ClientIndex).ThenBy(p => p.PlayerName).ToList();
			EnnemiPrioritaire = ennemis[equipe.IndexOf(player) % ennemis.Count];
		}

		void Publier()
		{
			// Objectif : celui de l'offensive coordonnée, sinon la cible du plus gros assaut en cours.
			var offensive = player.PlayerActor.TraitsImplementing<OffensiveCoordonneeBotModule>().FirstOrDefault(m => !m.IsTraitDisabled);
			var objectif = offensive?.Objectif;
			var nouveauxAssauts = squads.Squads.Where(s => s.Type == SquadCAType.Assault && s.IsValid && !assautsConnus.Contains(s)).ToList();
			assautsConnus.RemoveWhere(s => !squads.Squads.Contains(s));
			if (objectif == null && nouveauxAssauts.Count > 0)
				objectif = nouveauxAssauts.OrderByDescending(s => s.Units.Count).First().TargetActor;

			foreach (var s in nouveauxAssauts)
				assautsConnus.Add(s);

			if (objectif != null && !objectif.IsDead && objectif != Objectif)
			{
				Objectif = objectif;
				FinObjectif = world.WorldTick + Info.DureeObjectif;
			}
			else if (Objectif != null && (Objectif.IsDead || world.WorldTick > FinObjectif))
				Objectif = null;

			// Demande de renfort : menace vue près de la base.
			var batiments = world.ActorsHavingTrait<Building>().Where(b => b.Owner == player && !b.IsDead).ToList();
			Actor pire = null;
			var valeur = 0;
			if (batiments.Count > 0)
			{
				var centre = squads.GetRandomBaseCenter();
				foreach (var a in world.FindActorsInCircle(world.Map.CenterOfCell(centre), WDist.FromCells(Info.RayonBase)))
				{
					if (a.IsDead || !a.IsInWorld || player.RelationshipWith(a.Owner) != PlayerRelationship.Enemy || a.Info.HasTraitInfo<BuildingInfo>()
						|| !a.Info.HasTraitInfo<AttackBaseInfo>() || !AIUtilsCA.Connu(player, a))
						continue;

					var v = a.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;
					valeur += v;
					if (pire == null || v > (pire.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0))
						pire = a;
				}
			}

			if (valeur >= Info.SeuilRenfort && pire != null)
			{
				if (DemandeRenfort == null || world.WorldTick > FinDemande)
					RenfortsDemandes++;

				DemandeRenfort = pire;
				FinDemande = world.WorldTick + Info.ScanInterval * 4;
			}
			else if (world.WorldTick > FinDemande)
				DemandeRenfort = null;
		}

		// Offensive conjointe : partir avec l'allié qui attaque.
		void Rejoindre(IBot bot, List<CooperationBotModule> allies)
		{
			if (world.WorldTick < derniereConjointe + Info.DureeObjectif || DemandeRenfort != null)
				return;

			var appel = allies.Where(a => a.Objectif != null && !a.Objectif.IsDead && world.WorldTick <= a.FinObjectif
					&& AIUtilsCA.Connu(player, a.Objectif)
					&& player.RelationshipWith(a.Objectif.Owner) == PlayerRelationship.Enemy)
				.OrderByDescending(a => a.FinObjectif)
				.FirstOrDefault();
			if (appel == null)
				return;

			if (squads.ValeurAuRepos * 100 < squads.SeuilAssaut * Info.PartConjointe)
				return;

			var squad = squads.LancerAssaut(bot, appel.Objectif, 100);
			if (squad == null)
				return;

			derniereConjointe = world.WorldTick;
			Conjointes++;
		}

		// Renforts : aider un allié menacé, si l'on ne l'est pas soi-même.
		void Secourir(IBot bot, List<CooperationBotModule> allies)
		{
			if (DemandeRenfort != null)
				return;

			foreach (var allie in allies)
			{
				var menace = allie.DemandeRenfort;
				if (menace == null || menace.IsDead || world.WorldTick > allie.FinDemande || !AIUtilsCA.Connu(player, menace)
					|| player.RelationshipWith(menace.Owner) != PlayerRelationship.Enemy)
					continue;

				if (renfortsEnvoyes.TryGetValue(allie, out var t) && world.WorldTick < t + Info.DelaiRenfort)
					continue;

				var squad = squads.LancerAssaut(bot, menace, Info.PartRenfort);
				var escadrille = squads.Squads.FirstOrDefault(s => s.Type == SquadCAType.Air && s.IsValid
					&& s.FuzzyStateMachine.CurrentState is AirIdleStateCA
					&& s.Units.Any(u => u.Info.TraitInfos<ArmamentInfo>().Any(ar => ar.WeaponInfo != null
						&& ar.WeaponInfo.IsValidTarget(menace.GetEnabledTargetTypes()))));
				if (escadrille != null)
				{
					escadrille.TargetActor = menace;
					escadrille.FuzzyStateMachine.ChangeState(escadrille, new AirAttackStateCA(), true);
				}

				if (squad != null || escadrille != null)
				{
					renfortsEnvoyes[allie] = world.WorldTick;
					RenfortsFournis++;
				}
			}
		}
	}
}
