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
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Fictifs.Traits.BotModules.Squads;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Formations interarmes (Desperate AI). Les escouades d'assaut ne marchent plus en paquet :
	//  - Front : les unités résistantes (blindage lourd ou beaucoup de PV) vont au contact.
	//  - Soutien : l'infanterie et les unités légères suivent le front, un peu en retrait.
	//  - Artillerie : les longues portées restent derrière et tirent depuis le bout de leur portée.
	//  - Fragiles : unités sans arme contre le sol (DCA, soigneurs, transports…) au centre, protégées.
	// Sans unité de front, le soutien en tient lieu. Les rôles changent avec la composition.
	// Gestion des escouades (ce module, à chaque passage) :
	//  - Relève : une escouade d'assaut tombée sous SeuilReleve % de sa valeur et qui n'est pas au
	//    contact rentre à la base ; ses unités rejoignent la prochaine vague.
	//  - Réorganisation : deux escouades d'assaut proches fusionnent (pas d'unités éparpillées).
	//  - Réserve mobile : à la création d'un assaut, PartReserve % de la valeur (les unités les plus
	//    rapides) restent à la base pour la défendre (SquadManager).
	[TraitLocation(SystemActors.Player)]
	[Desc("AI combined-arms formations, squad relief and merging, mobile reserve.")]
	public class FormationBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two squad management passes.")]
		public readonly int ScanInterval = 50;

		[Desc("Units with at least this much health are front-line units (if not heavy-armored).")]
		public readonly int PvFront = 40000;

		[Desc("Armor types of front-line units.")]
		public readonly HashSet<string> ArmuresFront = new() { "Heavy" };

		[Desc("Units whose longest ground weapon reaches this far are artillery.")]
		public readonly WDist PorteeArtillerie = WDist.FromCells(8);

		[Desc("How far behind the front the support line stays (cells).")]
		public readonly int RetraitSoutien = 2;

		[Desc("How far behind the front the fragile units stay (cells).")]
		public readonly int RetraitFragiles = 4;

		[Desc("Assault squads below this percent of their initial value go home when not engaged.")]
		public readonly int SeuilReleve = 35;

		[Desc("Assault squads whose leaders are this close merge (cells).")]
		public readonly int DistanceFusion = 10;

		[Desc("No assault with fewer units than this (a lone unit waits for support).")]
		public readonly int EffectifMin = 4;

		[Desc("Percent of an attack force's value kept home as a mobile reserve (fastest units).")]
		public readonly int PartReserve = 15;

		public override object Create(ActorInitializer init) { return new FormationBotModule(init.Self, this); }
	}

	public class FormationBotModule : ConditionalTrait<FormationBotModuleInfo>, IBotTick
	{
		public enum Role { Front, Soutien, Artillerie, Fragile }

		readonly World world;
		readonly Player player;
		readonly Dictionary<string, (Role Role, WDist Portee)> roles = new();
		readonly Dictionary<SquadCA, int> valeurInitiale = new();
		SquadManagerBotModuleCA squads;
		int ticks;

		public int Releves { get; private set; }
		public int Fusions { get; private set; }

		public FormationBotModule(Actor self, FormationBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, FormationBotModule[]> CacheModules = new();

		public static FormationBotModule Pour(Player p)
		{
			if (p?.PlayerActor == null || p.PlayerActor.Disposed)
				return null;

			// Cache par joueur : appelé très souvent (filtres des cibles).
			if (!CacheModules.TryGetValue(p, out var modules))
			{
				modules = p.PlayerActor.TraitsImplementing<FormationBotModule>().ToArray();
				CacheModules.AddOrUpdate(p, modules);
			}

			foreach (var m in modules)
				if (!m.IsTraitDisabled)
					return m;

			return null;
		}

		static int Valeur(Actor a) => a.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;

		public (Role Role, WDist Portee) RoleDe(ActorInfo ai)
		{
			if (roles.TryGetValue(ai.Name, out var r))
				return r;

			var portee = WDist.Zero;
			var sol = false;
			foreach (var arm in ai.TraitInfos<ArmamentInfo>())
			{
				var w = arm.WeaponInfo;
				if (w == null || !w.ValidTargets.Any(t => t == "Ground" || t == "GroundActor" || t == "Vehicle" || t == "Infantry" || t == "Structure"))
					continue;

				sol = true;
				if (w.Range > portee)
					portee = w.Range;
			}

			Role role;
			if (!sol)
				role = Role.Fragile;
			else if (portee >= Info.PorteeArtillerie)
				role = Role.Artillerie;
			else
			{
				var armure = ai.TraitInfos<ArmorInfo>().FirstOrDefault()?.Type;
				var pv = ai.TraitInfoOrDefault<IHealthInfo>()?.MaxHP ?? 0;
				role = (armure != null && Info.ArmuresFront.Contains(armure)) || pv >= Info.PvFront ? Role.Front : Role.Soutien;
			}

			roles[ai.Name] = (role, portee);
			return (role, portee);
		}

		/// <summary>
		/// Donne les ordres d'une escouade terrestre qui marche ou combat vers destination (cible ou étape).
		/// Remplace l'« attaque-déplacement » de toute l'escouade vers la même case.
		/// </summary>
		public void Ordonner(SquadCA squad, Target destination, Actor cible, bool auContact, Func<Actor, bool> occupe = null)
		{
			var unites = squad.Units.Where(u => !u.IsDead && u.IsInWorld).ToList();
			if (unites.Count == 0)
				return;

			var groupes = unites.GroupBy(u => RoleDe(u.Info).Role).ToDictionary(g => g.Key, g => g.ToList());
			var avant = groupes.TryGetValue(Role.Front, out var f) && f.Count > 0 ? f
				: groupes.TryGetValue(Role.Soutien, out var so) && so.Count > 0 ? so : unites;

			var centre = new WPos((int)avant.Average(u => (long)u.CenterPosition.X), (int)avant.Average(u => (long)u.CenterPosition.Y), 0);
			var vers = destination.CenterPosition - centre;
			var longueur = Math.Max(1, vers.HorizontalLength);
			WVec Recul(int cases) => new(-vers.X * 1024 * cases / longueur, -vers.Y * 1024 * cases / longueur, 0);

			void Groupe(IEnumerable<Actor> qui, string ordre, Target ou)
			{
				var liste = qui.Where(u => occupe == null || !occupe(u)).ToArray();
				if (liste.Length > 0)
					squad.Bot.QueueOrder(new Order(ordre, null, ou, false, groupedActors: liste));
			}

			Target Case(WPos p)
			{
				var c = world.Map.CellContaining(p);
				return world.Map.Contains(c) ? Target.FromCell(world, c) : destination;
			}

			// Front (ou ce qui en tient lieu) : au contact.
			Groupe(avant, "AttackMove", destination);

			// Soutien : derrière le front pendant la marche, au contact une fois engagé.
			if (groupes.TryGetValue(Role.Soutien, out var soutien) && soutien != avant)
				Groupe(soutien, "AttackMove", auContact ? destination : Case(centre + Recul(Info.RetraitSoutien)));

			// Artillerie : au bout de sa portée, derrière le front.
			if (groupes.TryGetValue(Role.Artillerie, out var arti) && arti != avant)
			{
				foreach (var a in arti)
				{
					if (occupe != null && occupe(a))
						continue;

					var portee = RoleDe(a.Info).Portee;
					var ref_ = cible != null && cible.IsInWorld && !cible.IsDead ? cible.CenterPosition : destination.CenterPosition;
					var dist = (ref_ - a.CenterPosition).HorizontalLength;
					if (auContact && dist <= portee.Length)
						continue; // à portée : il tire, on le laisse.

					var poste = auContact
						? ref_ + Recul(Math.Max(1, portee.Length / 1024 - 1))
						: centre + Recul(Info.RetraitFragiles);
					squad.Bot.QueueOrder(new Order("AttackMove", a, Case(poste), false));
				}
			}

			// Fragiles : au centre, derrière le front.
			if (groupes.TryGetValue(Role.Fragile, out var fragiles) && fragiles != avant)
				Groupe(fragiles, "Move", Case(centre + Recul(Info.RetraitFragiles)));
		}

		/// <summary>Réserve mobile : les unités les plus rapides, jusqu'à PartReserve % de la valeur, restent à la base.</summary>
		public HashSet<Actor> Reserve(IReadOnlyCollection<Actor> candidats)
		{
			var garde = new HashSet<Actor>();
			var total = candidats.Sum(Valeur);
			var voulu = total * Info.PartReserve / 100;
			var cumul = 0;
			foreach (var a in candidats.Where(a => a.Info.HasTraitInfo<MobileInfo>() && RoleDe(a.Info).Role != Role.Fragile)
				.OrderByDescending(a => a.Info.TraitInfo<MobileInfo>().Speed))
			{
				if (cumul + Valeur(a) > voulu)
					continue;

				garde.Add(a);
				cumul += Valeur(a);
			}

			return garde;
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Formations", () => BotTickProtege(bot));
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

			var assauts = squads.Squads.Where(s => (s.Type == SquadCAType.Assault || s.Type == SquadCAType.Rush) && s.IsValid).ToList();
			foreach (var s in valeurInitiale.Keys.Where(s => !assauts.Contains(s)).ToList())
				valeurInitiale.Remove(s);

			foreach (var s in assauts)
			{
				var v = s.Units.Sum(Valeur);
				if (!valeurInitiale.TryGetValue(s, out var v0) || v > v0)
					valeurInitiale[s] = v0 = Math.Max(v, v0);

				// Relève : trop affaiblie et pas au contact.
				if (v0 > 0 && v * 100 < v0 * Info.SeuilReleve && !AuContact(s))
				{
					Releves++;
					valeurInitiale.Remove(s);
					s.FuzzyStateMachine.ChangeState(s, new GroundUnitsFleeStateCA(), true);
				}
			}

			// Réorganisation : fusion de deux assauts proches (le plus petit rejoint le plus gros).
			var d2 = Info.DistanceFusion * Info.DistanceFusion;
			foreach (var a in assauts)
			{
				if (!a.IsValid)
					continue;

				foreach (var b in assauts)
				{
					if (a == b || !b.IsValid || b.Units.Count > a.Units.Count)
						continue;

					var la = a.GetLeader();
					var lb = b.GetLeader();
					if (la == null || lb == null || (la.Location - lb.Location).LengthSquared > d2)
						continue;

					foreach (var u in b.Units.ToList())
						a.Units.Add(u);

					b.Units.Clear();
					Fusions++;
				}
			}
		}

		bool AuContact(SquadCA s)
		{
			var leader = s.GetLeader();
			if (leader == null)
				return false;

			return squads.FindClosestEnemy(leader, WDist.FromCells(squads.Info.AttackScanRadius)).Actor != null;
		}
	}
}
