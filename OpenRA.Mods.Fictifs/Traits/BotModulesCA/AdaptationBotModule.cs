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
using OpenRA.GameRules;
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Warheads;
using OpenRA.Primitives;
using OpenRA.Mods.Fictifs.Traits.BotModules.Squads;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Adaptation à l'adversaire (Desperate AI), à partir de ce que l'IA a vu (RenseignementBotModule) :
	//  - Menaces : valeur des forces ennemies vues récemment, par type d'unité, et ses grandes
	//    familles (infanterie, blindés, aviation, marine, défenses) ; la plus forte est la menace
	//    principale.
	//  - Contre-mesures : chaque unité que l'IA sait produire reçoit un poids (Poids, en %) selon les
	//    dégâts par seconde et par dollar de ses armes contre ce qui a été vu (Versus, cibles valides).
	//    Le UnitBuilder multiplie ses parts par ce poids : plus de DCA contre l'aviation, plus
	//    d'antichars contre les blindés, etc.
	//  - Apprentissage : chaque assaut est suivi (valeur engagée, perdue, détruite, zone visée). Un
	//    assaut perdu rend la zone suspecte et grossit les assauts suivants (BonusEscouade) ; deux
	//    échecs dans la même zone la font éviter un moment (ZoneEvitee) : l'IA cherche une autre cible
	//    au lieu de répéter une attaque inefficace. Une réussite fait baisser le bonus.
	//  - Défense antiaérienne : quand l'aviation ennemie vue pèse lourd, BesoinDCA donne le nombre de
	//    défenses antiaériennes voulues (le BaseBuilder les construit en priorité).
	[TraitLocation(SystemActors.Player)]
	[Desc("AI adaptation: counters the enemy forces it has seen and learns from its assaults.")]
	public class AdaptationBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two analyses.")]
		public readonly int ScanInterval = 125;

		[Desc("No counter weights below this seen enemy value.")]
		public readonly int ValeurMinimale = 2000;

		[Desc("Counter weight bounds (percent).")]
		public readonly int PoidsMin = 40;
		public readonly int PoidsMax = 300;

		[Desc("Side of the zones used to remember failed assaults (cells).")]
		public readonly int TailleZone = 16;

		[Desc("Failures in a zone before it is avoided.")]
		public readonly int EchecsEvitement = 2;

		[Desc("How long a failure is remembered (ticks).")]
		public readonly int MemoireEchecs = 7500;

		[Desc("How long a zone is avoided (ticks).")]
		public readonly int DureeEvitement = 4500;

		[Desc("Assault value added after a failure, removed after a success.")]
		public readonly int BonusParEchec = 1500;
		public readonly int BonusMax = 9000;

		[Desc("An assault failed when it lost more than this percent of the value it destroyed (and its units are gone).")]
		public readonly int SeuilEchec = 100;

		[Desc("Seen enemy air value for each wanted anti-air defense.")]
		public readonly int ValeurAirParDCA = 2500;
		public readonly int DCAMax = 8;

		public override object Create(ActorInitializer init) { return new AdaptationBotModule(init.Self, this); }
	}

	public class AdaptationBotModule : ConditionalTrait<AdaptationBotModuleInfo>, IBotTick
	{
		public enum Famille { Infanterie, Vehicule, Aviation, Marine, Defense }

		sealed class Assaut
		{
			public int Debut, ValeurEngagee, TuesDebut;
			public CPos? Zone;
			public HashSet<Actor> Unites;
		}

		readonly World world;
		readonly Player player;
		readonly Dictionary<string, int> poids = new();
		readonly Dictionary<string, int> menaceParType = new();
		readonly Dictionary<Famille, int> menaceParFamille = new();
		readonly Dictionary<SquadCA, Assaut> assauts = new();
		readonly List<(CPos Zone, int Tick)> echecs = new();
		readonly Dictionary<CPos, int> zonesEvitees = new();
		readonly Dictionary<(string, string), int> efficaciteCache = new();
		SquadManagerBotModuleCA squads;
		int ticks;

		public int BonusEscouade { get; private set; }
		public int BesoinDCA { get; private set; }
		public int Reussites { get; private set; }
		public int Echecs { get; private set; }
		public Famille? MenacePrincipale { get; private set; }
		public IReadOnlyDictionary<Famille, int> MenaceParFamille => menaceParFamille;

		public AdaptationBotModule(Actor self, AdaptationBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, AdaptationBotModule[]> CacheModules = new();

		public static AdaptationBotModule Pour(Player p)
		{
			if (p?.PlayerActor == null || p.PlayerActor.Disposed)
				return null;

			// Cache par joueur : appelé très souvent (filtres des cibles).
			if (!CacheModules.TryGetValue(p, out var modules))
			{
				modules = p.PlayerActor.TraitsImplementing<AdaptationBotModule>().ToArray();
				CacheModules.AddOrUpdate(p, modules);
			}

			foreach (var m in modules)
				if (!m.IsTraitDisabled)
					return m;

			return null;
		}

		/// <summary>Poids de production de ce type d'unité, en % (100 = inchangé).</summary>
		public int Poids(string type) => poids.TryGetValue(type, out var p) ? p : 100;

		/// <summary>La zone de cette cible est-elle à éviter (assauts répétés qui y ont échoué) ?</summary>
		public bool ZoneEvitee(CPos c) => zonesEvitees.TryGetValue(Zone(c), out var fin) && fin > world.WorldTick;

		CPos Zone(CPos c) => new(c.X / Info.TailleZone, c.Y / Info.TailleZone);

		public static Famille FamilleDe(ActorInfo ai)
		{
			if (ai.HasTraitInfo<AircraftInfo>())
				return Famille.Aviation;

			if (ai.HasTraitInfo<BuildingInfo>())
				return Famille.Defense;

			var types = ai.TraitInfos<ITargetableInfo>().SelectMany(t => t.GetTargetTypes()).Select(t => t.ToString()).ToHashSet();
			if (types.Contains("Infantry"))
				return Famille.Infanterie;

			if (types.Contains("Ship") || (types.Contains("WaterActor") && !types.Contains("GroundActor")))
				return Famille.Marine;

			return Famille.Vehicule;
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Adaptation", () => BotTickProtege(bot));
		}

		void BotTickProtege(IBot bot)
		{
			if (IsTraitDisabled || --ticks > 0)
				return;

			ticks = Info.ScanInterval;
			if (squads == null || squads.IsTraitDisabled)
				squads = player.PlayerActor.TraitsImplementing<SquadManagerBotModuleCA>().FirstOrDefault(m => !m.IsTraitDisabled);

			AnalyserMenaces();
			CalculerPoids();
			SuivreAssauts();
		}

		// --- Menaces ------------------------------------------------------------------------------

		void AnalyserMenaces()
		{
			menaceParType.Clear();
			menaceParFamille.Clear();
			var r = RenseignementBotModule.Pour(player);
			if (r == null)
				return;

			var limite = world.WorldTick - r.Info.MemoireObservations;
			foreach (var o in r.Observations.Where(o => o.Tick >= limite))
				Ajouter(o.Type);

			// Défenses connues (bâtiments armés vus).
			foreach (var b in r.BatimentsConnus.Where(b => !b.IsDead && b.Info.HasTraitInfo<AttackBaseInfo>()))
				Ajouter(b.Info.Name);

			MenacePrincipale = menaceParFamille.Count == 0 ? null : menaceParFamille.MaxBy(kv => kv.Value).Key;

			var air = menaceParFamille.GetValueOrDefault(Famille.Aviation);
			BesoinDCA = Math.Min(Info.DCAMax, air / Math.Max(1, Info.ValeurAirParDCA));
		}

		void Ajouter(string type)
		{
			if (!world.Map.Rules.Actors.TryGetValue(type, out var ai))
				return;

			var valeur = ai.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;
			if (valeur <= 0)
				return;

			menaceParType[type] = menaceParType.GetValueOrDefault(type) + valeur;
			var f = FamilleDe(ai);
			menaceParFamille[f] = menaceParFamille.GetValueOrDefault(f) + valeur;
		}

		// --- Contre-mesures -----------------------------------------------------------------------

		void CalculerPoids()
		{
			poids.Clear();
			var total = menaceParType.Values.Sum();
			if (total < Info.ValeurMinimale)
				return;

			var candidats = world.ActorsWithTrait<ProductionQueue>()
				.Where(q => q.Actor.Owner == player && q.Trait.Enabled)
				.SelectMany(q => q.Trait.BuildableItems())
				.Where(ai => !ai.HasTraitInfo<BuildingInfo>() && ai.HasTraitInfo<AttackBaseInfo>())
				.Select(ai => ai.Name)
				.Distinct()
				.ToList();
			if (candidats.Count == 0)
				return;

			var scores = new Dictionary<string, long>();
			foreach (var c in candidats)
			{
				var ai = world.Map.Rules.Actors[c];
				var cout = Math.Max(100, ai.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0);
				long s = 0;
				foreach (var (type, valeur) in menaceParType)
					s += (long)valeur * Efficacite(c, type) / cout;

				scores[c] = s;
			}

			var moyenne = Math.Max(1, scores.Values.Sum() / scores.Count);
			foreach (var (c, s) in scores)
				poids[c] = (int)Math.Clamp(100 * s / moyenne, Info.PoidsMin, Info.PoidsMax);
		}

		// Dégâts par seconde (×100) de l'unité contre ce type, sa meilleure arme.
		int Efficacite(string unite, string cible)
		{
			if (efficaciteCache.TryGetValue((unite, cible), out var e))
				return e;

			var ua = world.Map.Rules.Actors[unite];
			var ca = world.Map.Rules.Actors[cible];
			var types = new BitSet<TargetableType>(ca.TraitInfos<ITargetableInfo>().SelectMany(t => t.GetTargetTypes()).Select(t => t.ToString()).ToArray());
			var armure = ca.TraitInfos<ArmorInfo>().FirstOrDefault()?.Type;

			var meilleure = 0;
			foreach (var arm in ua.TraitInfos<ArmamentInfo>())
			{
				var w = arm.WeaponInfo;
				if (w == null || !w.IsValidTarget(types))
					continue;

				var degats = 0;
				foreach (var wh in w.Warheads.OfType<DamageWarhead>())
				{
					if (!wh.ValidTargets.Overlaps(types) || wh.InvalidTargets.Overlaps(types))
						continue;

					var versus = armure != null && wh.Versus.TryGetValue(armure, out var v) ? v : 100;
					degats += wh.Damage * versus / 100;
				}

				var dps = degats * w.Burst * 25 / Math.Max(1, w.ReloadDelay + (w.Burst - 1) * (w.BurstDelays.Length > 0 ? w.BurstDelays[0] : 0));
				meilleure = Math.Max(meilleure, dps);
			}

			efficaciteCache[(unite, cible)] = meilleure;
			return meilleure;
		}

		// --- Apprentissage ------------------------------------------------------------------------

		void SuivreAssauts()
		{
			var t = world.WorldTick;
			echecs.RemoveAll(e => e.Tick < t - Info.MemoireEchecs);
			foreach (var z in zonesEvitees.Where(z => z.Value <= t).Select(z => z.Key).ToList())
				zonesEvitees.Remove(z);

			if (squads == null)
				return;

			var actifs = squads.Squads.Where(s => s.Type == SquadCAType.Assault || s.Type == SquadCAType.Rush).ToHashSet();
			foreach (var s in actifs)
			{
				if (!assauts.TryGetValue(s, out var a))
				{
					a = new Assaut { Debut = t, TuesDebut = player.PlayerActor.TraitOrDefault<PlayerStatistics>()?.KillsCost ?? 0, Unites = new HashSet<Actor>() };
					assauts[s] = a;
				}

				foreach (var u in s.Units)
					if (a.Unites.Add(u))
						a.ValeurEngagee += u.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0;

				if (a.Zone == null && s.TargetActor != null && !s.TargetActor.IsDead && s.TargetActor.IsInWorld)
					a.Zone = Zone(s.TargetActor.Location);
			}

			foreach (var (s, a) in assauts.Where(kv => !actifs.Contains(kv.Key) || kv.Key.Units.Count == 0).ToList())
			{
				assauts.Remove(s);
				Conclure(a);
			}
		}

		void Conclure(Assaut a)
		{
			var restant = a.Unites.Where(u => !u.IsDead && u.IsInWorld).Sum(u => u.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0);
			var perdu = a.ValeurEngagee - restant;
			var tue = (player.PlayerActor.TraitOrDefault<PlayerStatistics>()?.KillsCost ?? 0) - a.TuesDebut;
			if (a.ValeurEngagee <= 0)
				return;

			if (perdu * 100 > tue * Info.SeuilEchec && perdu * 2 > a.ValeurEngagee)
			{
				Echecs++;
				BonusEscouade = Math.Min(Info.BonusMax, BonusEscouade + Info.BonusParEchec);
				if (a.Zone != null)
				{
					echecs.Add((a.Zone.Value, world.WorldTick));
					if (echecs.Count(e => e.Zone == a.Zone.Value) >= Info.EchecsEvitement)
						zonesEvitees[a.Zone.Value] = world.WorldTick + Info.DureeEvitement;
				}
			}
			else
			{
				Reussites++;
				BonusEscouade = Math.Max(0, BonusEscouade - Info.BonusParEchec * 2 / 3);
			}
		}
	}
}
