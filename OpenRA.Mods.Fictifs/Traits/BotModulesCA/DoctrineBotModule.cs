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
	// Doctrine aérienne et navale (Desperate AI) :
	//  - Chasseurs (escadrilles sans arme contre le sol) : supériorité aérienne. Ils attaquent l'aviation
	//    ennemie vue ; sans proie, ils couvrent la force amie la plus précieuse en marche (assaut,
	//    débarquement) ou, à défaut, patrouillent au-dessus de la base.
	//  - Bombardiers et hélicoptères d'attaque : cibles choisies par valeur (économie, production,
	//    technologie, défenses) divisée par la DCA connue autour ; jamais une cible non vue.
	//  - Marine : une escadre au repos escorte les transports navals chargés de l'IA (débarquements,
	//    navettes), en se plaçant sur leur route.
	// La reconnaissance aérienne (drones, avions espions) est dans RenseignementBotModule (ScoutAirTypes).
	[TraitLocation(SystemActors.Player)]
	[Desc("AI air and naval doctrine: fighter cover, value-based bombing, naval escort of transports.")]
	public class DoctrineBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two cover orders for a fighter squad.")]
		public readonly int IntervalleCouverture = 75;

		[Desc("Known anti-air defenses and units are counted this far from a bombing target (cells).")]
		public readonly int RayonDCA = 8;

		[Desc("Bombing priority (percent) of target types; others 100.")]
		public readonly Dictionary<string, int> PrioritesBombardement = new();

		[Desc("Transports escorted by the navy must carry at least this many passengers.")]
		public readonly int PassagersEscorte = 1;

		public override object Create(ActorInitializer init) { return new DoctrineBotModule(init.Self, this); }
	}

	public class DoctrineBotModule : ConditionalTrait<DoctrineBotModuleInfo>
	{
		static readonly BitSet<TargetableType> CiblesAir = new("AirborneActor");
		static readonly BitSet<TargetableType> CiblesSol = new("Ground", "GroundActor", "Structure", "Vehicle", "Infantry");

		readonly World world;
		readonly Player player;
		readonly Dictionary<SquadCA, int> derniereCouverture = new();
		readonly Dictionary<string, bool> chasseurs = new();

		public int Couvertures { get; private set; }
		public int Bombardements { get; private set; }
		public int Escortes { get; private set; }

		public DoctrineBotModule(Actor self, DoctrineBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, DoctrineBotModule[]> CacheModules = new();

		public static DoctrineBotModule Pour(Player p)
		{
			if (p?.PlayerActor == null || p.PlayerActor.Disposed)
				return null;

			// Cache par joueur : appelé très souvent (filtres des cibles).
			if (!CacheModules.TryGetValue(p, out var modules))
			{
				modules = p.PlayerActor.TraitsImplementing<DoctrineBotModule>().ToArray();
				CacheModules.AddOrUpdate(p, modules);
			}

			foreach (var m in modules)
				if (!m.IsTraitDisabled)
					return m;

			return null;
		}

		bool EstChasseur(ActorInfo ai)
		{
			if (chasseurs.TryGetValue(ai.Name, out var c))
				return c;

			var armes = ai.TraitInfos<ArmamentInfo>().Select(a => a.WeaponInfo).Where(w => w != null).ToList();
			c = armes.Count > 0 && armes.Any(w => w.IsValidTarget(CiblesAir)) && !armes.Any(w => w.IsValidTarget(CiblesSol));
			chasseurs[ai.Name] = c;
			return c;
		}

		public bool EstChasse(SquadCA s) => s.Units.Count > 0 && s.Units.All(u => EstChasseur(u.Info));

		/// <summary>Chasseurs sans proie : couvrir la force amie la plus précieuse en marche, sinon la base.</summary>
		public void Couvrir(SquadCA s, SquadManagerBotModuleCA squads)
		{
			if (derniereCouverture.TryGetValue(s, out var t) && world.WorldTick < t + Info.IntervalleCouverture)
				return;

			derniereCouverture[s] = world.WorldTick;
			foreach (var mort in derniereCouverture.Keys.Where(k => !k.IsValid).ToList())
				derniereCouverture.Remove(mort);

			var force = squads.Squads
				.Where(x => (x.Type == SquadCAType.Assault || x.Type == SquadCAType.Rush || x.Type == SquadCAType.Naval) && x.IsValid && x.TargetActor != null)
				.OrderByDescending(x => x.Units.Sum(u => u.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0))
				.FirstOrDefault();

			var point = force?.GetLeader()?.Location ?? squads.GetRandomBaseCenter();
			var prets = s.Units.Where(u => !u.IsDead && u.IsInWorld && !s.RearmingUnits.Contains(u)
				&& u.TraitsImplementing<AmmoPool>().All(p => p.HasAmmo)).ToArray();
			if (prets.Length == 0)
				return;

			Couvertures++;
			s.Bot.QueueOrder(new Order("AttackMove", null, Target.FromCell(world, point), false, groupedActors: prets));
		}

		/// <summary>Priorité de bombardement de cette cible (valeur × priorité ÷ DCA connue autour).</summary>
		public long NoteBombardement(Actor cible, IEnumerable<string> typesDCA)
		{
			var valeur = cible.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;
			if (valeur <= 0)
				return 0;

			var prio = Info.PrioritesBombardement.TryGetValue(cible.Info.Name, out var p) ? p : 100;
			var dca = typesDCA.ToHashSet();
			var r2 = (long)Info.RayonDCA * Info.RayonDCA;
			var menace = world.FindActorsInCircle(cible.CenterPosition, WDist.FromCells(Info.RayonDCA))
				.Count(a => !a.IsDead && player.RelationshipWith(a.Owner) == PlayerRelationship.Enemy && AIUtilsCA.Connu(player, a)
					&& (dca.Contains(a.Info.Name) || (a.Info.HasTraitInfo<AttackBaseInfo>() && !a.Info.HasTraitInfo<AircraftInfo>()
						&& a.Info.TraitInfos<ArmamentInfo>().Any(ar => ar.WeaponInfo != null && ar.WeaponInfo.IsValidTarget(CiblesAir))))
					&& (a.Location - cible.Location).LengthSquared <= r2);

			return (long)valeur * prio / (100 * (1 + 2 * menace));
		}

		public void NoterBombardement() => Bombardements++;

		/// <summary>Point d'escorte d'une escadre au repos : le transport naval chargé le plus proche, ou null.</summary>
		public CPos? PointEscorte(SquadCA navale)
		{
			var leader = navale.GetLeader();
			if (leader == null)
				return null;

			var transport = world.ActorsHavingTrait<Cargo>()
				.Where(a => a.Owner == player && !a.IsDead && a.IsInWorld && !a.IsIdle
					&& !a.Info.HasTraitInfo<AircraftInfo>() && !a.Info.HasTraitInfo<BuildingInfo>()
					&& a.Trait<Cargo>().PassengerCount >= Info.PassagersEscorte
					&& world.Map.GetTerrainInfo(a.Location).Type == "Water")
				.ClosestTo(leader.CenterPosition);

			if (transport == null)
				return null;

			Escortes++;
			return transport.Location;
		}
	}
}
