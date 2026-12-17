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
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Renseignement honnête (Desperate AI) : l'IA ne connaît que ce qu'un joueur saurait.
	//  - Unités ennemies : seulement celles qu'elle voit en ce moment.
	//  - Bâtiments ennemis : ceux qu'elle voit, et ceux qu'elle a déjà vus (mémoire, comme le
	//    brouillard de guerre d'un joueur), oubliés quand elle revoit leur emplacement vide.
	//  - Observations datées (type, propriétaire, position) : servent à compter les menaces vues
	//    récemment (aviation…) sans regarder à travers le brouillard.
	//  - Reconnaissance : un éclaireur (unité rapide de ScoutTypes, prise aux escouades ou
	//    produite) visite les points de départ de la carte (connus de tous les joueurs), puis les
	//    zones inexplorées, puis refait le tour de temps en temps.
	// Les autres modules de l'IA passent par AIUtilsCA.Connu(player, acteur) : sans ce module (autres
	// IA), tout reste connu comme avant.
	[TraitLocation(SystemActors.Player)]
	[Desc("Honest AI intelligence: the bot only knows the enemy actors it sees or the buildings it has seen,",
		"and sends scouts to find the enemy.")]
	public class RenseignementBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two scans.")]
		public readonly int ScanInterval = 25;

		[Desc("How long a sighting is remembered for threat counts (ticks).")]
		public readonly int MemoireObservations = 3000;

		[ActorReference]
		[Desc("Fast units used as scouts, in order of preference.")]
		public readonly string[] ScoutTypes = { };

		[ActorReference]
		[Desc("Aircraft used as air scouts (drones, spy planes): they also fly over the known enemy bases.")]
		public readonly HashSet<string> ScoutAirTypes = new();

		[Desc("Number of scouts at a time.")]
		public readonly int Eclaireurs = 1;

		[Desc("No scouting before this game time (ticks).")]
		public readonly int DelaiDebut = 250;

		[Desc("Ticks between two scouting tours once the enemy is known.")]
		public readonly int IntervalleTournee = 2250;

		[Desc("A point is checked when a cell this close to it is visible (cells).")]
		public readonly int RayonVerification = 5;

		[Desc("Ticks before an unmoving scout gets a new destination.")]
		public readonly int PatienceEclaireur = 375;

		[Desc("How long an enemy that fired at the bot from the fog stays known (ticks).")]
		public readonly int DureeSignalement = 125;

		[Desc("Actor types never used as scouts (harvesters, MCVs, specialists...).")]
		public readonly HashSet<string> JamaisEclaireurs = new();

		[Desc("Most expensive unit used as a ground scout (artillery never).")]
		public readonly int CoutMaxEclaireur = 700;

		[Desc("Minimum ticks between two scout production orders.")]
		public readonly int IntervalleProduction = 1500;

		public override object Create(ActorInitializer init) { return new RenseignementBotModule(init.Self, this); }
	}

	public class RenseignementBotModule : ConditionalTrait<RenseignementBotModuleInfo>, IBotTick
	{
		public struct Observation
		{
			public string Type;
			public Player Owner;
			public CPos Location;
			public int Tick;
		}

		sealed class Eclaireur
		{
			public Actor Actor;
			public bool Aerien;
			public CPos? Destination;
			public CPos DernierePosition;
			public int Immobile;
		}

		readonly World world;
		readonly Player player;
		readonly HashSet<Actor> batimentsConnus = new();
		readonly Dictionary<uint, Observation> observations = new();
		readonly Dictionary<Actor, int> signales = new();
		readonly List<Eclaireur> eclaireurs = new();
		readonly List<CPos> pointsDepart = new();
		readonly HashSet<CPos> pointsVerifies = new();
		readonly HashSet<CPos> visites = new();
		SquadManagerBotModuleCA squads;
		int ticks, prochaineTournee, prochaineProduction;

		public RenseignementBotModule(Actor self, RenseignementBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		protected override void Created(Actor self)
		{
			// Points de départ de la carte : connus de tous les joueurs (ils figurent sur l'aperçu).
			foreach (var def in world.Map.ActorDefinitions)
			{
				if (def.Value.Value != "mpspawn")
					continue;

				var loc = def.Value.Nodes.FirstOrDefault(n => n.Key == "Location");
				if (loc != null)
					pointsDepart.Add(FieldLoader.GetValue<CPos>("Location", loc.Value.Value));
			}

			base.Created(self);
		}

		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, RenseignementBotModule[]> CacheModules = new();

		/// <summary>Module actif pour ce joueur, ou null (IA non concernée : elle sait tout, comme avant).</summary>
		public static RenseignementBotModule Pour(Player p)
		{
			if (p?.PlayerActor == null || p.PlayerActor.Disposed)
				return null;

			// Cache par joueur : appelé très souvent (filtres des cibles).
			if (!CacheModules.TryGetValue(p, out var modules))
			{
				modules = p.PlayerActor.TraitsImplementing<RenseignementBotModule>().ToArray();
				CacheModules.AddOrUpdate(p, modules);
			}

			foreach (var m in modules)
				if (!m.IsTraitDisabled)
					return m;

			return null;
		}

		/// <summary>L'IA connaît-elle cet acteur ?</summary>
		public bool Connu(Actor a)
		{
			if (a == null || a.Disposed)
				return false;

			if (a.Owner == player || a.Owner.IsAlliedWith(player))
				return true;

			if (a.IsInWorld && a.CanBeViewedByPlayer(player))
				return true;

			if (batimentsConnus.Contains(a) || (signales.TryGetValue(a, out var fin) && fin >= world.WorldTick))
				return true;

			// Renseignement partagé par les IA alliées (CooperationBotModule).
			return CooperationBotModule.Pour(player)?.ConnuDesAllies(a) ?? false;
		}

		/// <summary>Un ennemi vient de tirer sur l'IA : elle sait d'où, quelques secondes (riposte).</summary>
		public void Signaler(Actor tireur)
		{
			signales[tireur] = world.WorldTick + Info.DureeSignalement;
		}

		/// <summary>Nombre d'acteurs ennemis distincts vus depuis MemoireObservations ticks, selon leur type.</summary>
		public int CompteVus(ICollection<string> types)
		{
			var limite = world.WorldTick - Info.MemoireObservations;
			return observations.Values.Count(o => o.Tick >= limite && types.Contains(o.Type));
		}

		public IEnumerable<Observation> Observations => observations.Values;

		public IEnumerable<Actor> BatimentsConnus => batimentsConnus;

		public IEnumerable<Actor> ActeursEclaireurs => eclaireurs.Select(e => e.Actor);

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Renseignement", () => BotTickProtege(bot));
		}

		void BotTickProtege(IBot bot)
		{
			if (IsTraitDisabled || --ticks > 0)
				return;

			ticks = Info.ScanInterval;
			if (squads == null || squads.IsTraitDisabled)
				squads = player.PlayerActor.TraitsImplementing<SquadManagerBotModuleCA>().FirstOrDefault(m => !m.IsTraitDisabled);

			Observer();
			Reconnaitre(bot);
		}

		void Observer()
		{
			var t = world.WorldTick;
			foreach (var a in world.Actors)
			{
				if (a.IsDead || !a.IsInWorld || a.Owner.NonCombatant || player.RelationshipWith(a.Owner) != PlayerRelationship.Enemy)
					continue;

				if (!a.CanBeViewedByPlayer(player))
					continue;

				if (a.Info.HasTraitInfo<BuildingInfo>())
					batimentsConnus.Add(a);
				else if (a.Info.HasTraitInfo<IPositionableInfo>())
					observations[a.ActorID] = new Observation { Type = a.Info.Name, Owner = a.Owner, Location = a.Location, Tick = t };
			}

			// Oubli : bâtiment capturé ou vendu dont l'emplacement est revu, ou disparu (un acteur détruit
			// ne peut de toute façon plus être visé).
			batimentsConnus.RemoveWhere(b => b.Disposed
				|| ((b.IsDead || !b.IsInWorld || player.RelationshipWith(b.Owner) != PlayerRelationship.Enemy)
					&& player.Shroud.IsVisible(b.Location)));

			foreach (var k in signales.Where(s => s.Value < t || s.Key.IsDead).Select(s => s.Key).ToList())
				signales.Remove(k);

			var limite = t - Info.MemoireObservations;
			foreach (var k in observations.Where(o => o.Value.Tick < limite).Select(o => o.Key).ToList())
				observations.Remove(k);

			foreach (var p in pointsDepart)
				if (!pointsVerifies.Contains(p) && VuPres(p))
					pointsVerifies.Add(p);
		}

		bool VuPres(CPos c)
		{
			foreach (var v in world.Map.FindTilesInCircle(c, Info.RayonVerification))
				if (world.Map.Contains(v) && player.Shroud.IsVisible(v))
					return true;

			return false;
		}

		// --- Reconnaissance -----------------------------------------------------------------------

		void Reconnaitre(IBot bot)
		{
			if (world.WorldTick < Info.DelaiDebut || Info.ScoutTypes.Length == 0)
				return;

			foreach (var e in eclaireurs.Where(e => e.Actor.IsDead || !e.Actor.IsInWorld || e.Actor.Owner != player).ToList())
			{
				eclaireurs.Remove(e);
				if (!e.Actor.IsDead && e.Actor.IsInWorld)
					squads?.Release(e.Actor);
			}

			// Ennemi connu : une tournée de temps en temps seulement (ses bâtiments peuvent changer).
			var ennemiConnu = batimentsConnus.Any(b => !b.IsDead);
			if (ennemiConnu && eclaireurs.Count == 0 && world.WorldTick < prochaineTournee)
				return;

			// Éclaireur aérien (drone…) : un à la fois, s'il y en a un de libre.
			if (!eclaireurs.Any(e => e.Aerien))
			{
				var drone = world.Actors.Where(x => x.Owner == player && !x.IsDead && x.IsInWorld && Info.ScoutAirTypes.Contains(x.Info.Name)
						&& eclaireurs.All(e => e.Actor != x))
					.FirstOrDefault();
				if (drone != null)
				{
					squads?.Reserve(drone);
					eclaireurs.Add(new Eclaireur { Actor = drone, Aerien = true, DernierePosition = drone.Location });
				}
			}

			while (eclaireurs.Count(e => !e.Aerien) < Info.Eclaireurs)
			{
				var a = ChoisirEclaireur();
				if (a == null)
				{
					ProduireEclaireur(bot);
					break;
				}

				squads?.Reserve(a);
				eclaireurs.Add(new Eclaireur { Actor = a, DernierePosition = a.Location });
			}

			foreach (var e in eclaireurs.ToList())
				Piloter(bot, e, ennemiConnu);
		}

		bool PeutEclairer(ActorInfo ai)
		{
			var m = ai.TraitInfoOrDefault<MobileInfo>();
			return m != null && !ai.HasTraitInfo<AircraftInfo>() && !ai.HasTraitInfo<HarvesterInfo>()
				&& !ai.HasTraitInfo<TransformsInfo>() && !Info.JamaisEclaireurs.Contains(ai.Name)
				&& (ai.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0) <= Info.CoutMaxEclaireur
				&& !ai.TraitInfos<ArmamentInfo>().Any(a => a.WeaponInfo != null && a.WeaponInfo.Range >= WDist.FromCells(7));
		}

		// Plus rapide d'abord, puis moins cher.
		static int Note(ActorInfo ai) => ai.TraitInfo<MobileInfo>().Speed * 4 - (ai.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0) / 50;

		Actor ChoisirEclaireur()
		{
			var libres = world.Actors.Where(x => x.Owner == player && !x.IsDead && x.IsInWorld && x.IsIdle
					&& eclaireurs.All(e => e.Actor != x) && (squads == null || !squads.IsReserved(x)))
				.ToList();

			foreach (var type in Info.ScoutTypes)
			{
				var a = libres.Where(x => x.Info.Name == type).ClosestTo(world.Map.CenterOfCell(Maison()));
				if (a != null)
					return a;
			}

			// Sinon l'unité libre la plus rapide (et pas trop chère) de l'armée.
			return libres.Where(x => PeutEclairer(x.Info)).OrderByDescending(x => Note(x.Info)).FirstOrDefault();
		}

		void ProduireEclaireur(IBot bot)
		{
			if (world.WorldTick < prochaineProduction)
				return;

			foreach (var q in world.ActorsWithTrait<ProductionQueue>().Where(q => q.Actor.Owner == player && q.Trait.Enabled))
			{
				if (q.Trait.AllQueued().Any())
					continue;

				var possibles = q.Trait.BuildableItems().Where(PeutEclairer).ToList();
				var choix = Info.ScoutTypes.Select(t => possibles.FirstOrDefault(p => p.Name == t)).FirstOrDefault(p => p != null)
					?? possibles.OrderByDescending(Note).FirstOrDefault();
				if (choix == null)
					continue;

				bot.QueueOrder(Order.StartProduction(q.Actor, choix.Name, 1));
				prochaineProduction = world.WorldTick + Info.IntervalleProduction;
				return;
			}
		}

		void Piloter(IBot bot, Eclaireur e, bool ennemiConnu)
		{
			var a = e.Actor;
			if (a.Location == e.DernierePosition)
				e.Immobile += Info.ScanInterval;
			else
				e.Immobile = 0;

			e.DernierePosition = a.Location;

			var arrive = e.Destination != null && (VuPres(e.Destination.Value) && (a.Location - e.Destination.Value).LengthSquared <= 9
				|| pointsVerifies.Contains(e.Destination.Value));
			if (e.Destination != null && !arrive && e.Immobile < Info.PatienceEclaireur)
				return;

			e.Immobile = 0;
			if (e.Destination != null)
				visites.Add(e.Destination.Value);

			e.Destination = ProchainPoint(a, e.Aerien);
			if (e.Destination == null)
			{
				// Tournée finie : l'éclaireur rentre dans les rangs ; la prochaine tournée repart de zéro.
				eclaireurs.Remove(e);
				squads?.Release(a);
				pointsVerifies.Clear();
				visites.Clear();
				if (e.Aerien)
					bot.QueueOrder(new Order("ReturnToBase", a, false));

				prochaineTournee = world.WorldTick + Info.IntervalleTournee;
				return;
			}

			bot.QueueOrder(new Order("Move", a, Target.FromCell(world, e.Destination.Value), false));
		}

		CPos? ProchainPoint(Actor a, bool aerien)
		{
			var mobile = a.TraitOrDefault<Mobile>();
			bool Atteignable(CPos c) => mobile == null || mobile.PathFinder.PathExistsForLocomotor(mobile.Locomotor, a.Location, c);

			var depart = pointsDepart
				.Where(p => !pointsVerifies.Contains(p) && (p - Maison()).LengthSquared > 100 && Atteignable(p))
				.OrderBy(p => (p - a.Location).LengthSquared)
				.Select(p => (CPos?)p)
				.FirstOrDefault();
			if (depart != null)
				return depart;

			// Plus de point de départ à voir : une zone encore inexplorée, s'il en reste et que l'ennemi
			// n'est toujours pas trouvé.
			if (batimentsConnus.Any(b => !b.IsDead))
			{
				// Un drone réobserve les bases ennemies connues (bâtiments pas revus depuis longtemps).
				if (!aerien)
					return null;

				return batimentsConnus.Where(b => !b.IsDead && !visites.Contains(b.Location))
					.Select(b => (CPos?)b.Location)
					.OrderBy(c => (c.Value - a.Location).LengthSquared)
					.FirstOrDefault();
			}

			var bounds = world.Map.Bounds;
			for (var i = 0; i < 40; i++)
			{
				var c = new MPos(world.LocalRandom.Next(bounds.Left, bounds.Right), world.LocalRandom.Next(bounds.Top, bounds.Bottom)).ToCPos(world.Map);
				if (world.Map.Contains(c) && !player.Shroud.IsExplored(c) && Atteignable(c))
					return c;
			}

			return null;
		}

		CPos Maison()
		{
			var b = world.ActorsHavingTrait<BaseProvider>().FirstOrDefault(x => x.Owner == player && !x.IsDead)
				?? world.ActorsHavingTrait<Building>().FirstOrDefault(x => x.Owner == player && !x.IsDead);
			return b?.Location ?? CPos.Zero;
		}
	}
}
