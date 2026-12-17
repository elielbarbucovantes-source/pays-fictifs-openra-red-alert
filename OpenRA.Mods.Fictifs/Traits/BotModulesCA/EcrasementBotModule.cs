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
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Écrasement volontaire (Desperate AI) : un écraseur (Maxi Panard) qui voit une unité ennemie
	// écrasable tout près quitte un instant son escouade et marche dessus, puis y retourne. Il
	// préfère les véhicules (les plus chers) à l'infanterie, et ne s'éloigne pas de plus de
	// Rayon cases. Ses armes continuent de tirer pendant ce temps.
	[TraitLocation(SystemActors.Player)]
	[Desc("AI use of crushers (Maxi Panard): walks over nearby crushable enemy units on purpose.")]
	public class EcrasementBotModuleInfo : ConditionalTraitInfo
	{
		[ActorReference]
		[FieldLoader.Require]
		[Desc("Crusher actor types.")]
		public readonly HashSet<string> Types = new();

		[Desc("Ticks between two checks.")]
		public readonly int ScanInterval = 10;

		[Desc("Search radius for a prey (cells).")]
		public readonly int Rayon = 6;

		[Desc("Give up a prey after this many ticks.")]
		public readonly int DureeMax = 150;

		public override object Create(ActorInitializer init) { return new EcrasementBotModule(init.Self, this); }
	}

	public class EcrasementBotModule : ConditionalTrait<EcrasementBotModuleInfo>, IBotTick
	{
		sealed class Chasse
		{
			public Actor Proie;
			public CPos Visee;
			public int Fin;
		}

		readonly World world;
		readonly Player player;
		readonly Dictionary<Actor, Chasse> chasses = new();
		SquadManagerBotModuleCA squads;
		int ticks;

		public EcrasementBotModule(Actor self, EcrasementBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Écrasement", () => BotTickProtege(bot));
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

			// Fins de chasse : proie écrasée ou disparue, temps écoulé, écraseur mort.
			foreach (var kv in chasses.ToList())
			{
				var e = kv.Key;
				if (e.IsDead || !e.IsInWorld)
				{
					chasses.Remove(e);
					continue;
				}

				var c = kv.Value;
				if (c.Proie.IsDead || !c.Proie.IsInWorld || world.WorldTick > c.Fin || !AIUtilsCA.Connu(player, c.Proie))
				{
					chasses.Remove(e);
					squads.Release(e);
				}
				else if (e.IsIdle || c.Proie.Location != c.Visee)
				{
					// La proie bouge : on la suit.
					c.Visee = c.Proie.Location;
					bot.QueueOrder(new Order("Move", e, Target.FromCell(world, AuDela(e, c.Proie)), false));
				}
			}

			foreach (var e in world.Actors.Where(a => a.Owner == player && !a.IsDead && a.IsInWorld && Info.Types.Contains(a.Info.Name)).ToList())
			{
				if (chasses.ContainsKey(e) || squads.IsReserved(e))
					continue;

				var mobile = e.TraitOrDefault<Mobile>();
				if (mobile == null)
					continue;

				var proie = ChoisirProie(e, mobile);
				if (proie == null)
					continue;

				squads.Reserve(e);
				chasses[e] = new Chasse { Proie = proie, Visee = proie.Location, Fin = world.WorldTick + Info.DureeMax };
				bot.QueueOrder(new Order("Move", e, Target.FromCell(world, AuDela(e, proie)), false));
			}
		}

		// On écrase en passant : la destination est 2 cases au-delà de la proie, dans l'axe de la charge
		// (un ordre vers la case occupée s'arrêterait à côté).
		CPos AuDela(Actor e, Actor proie)
		{
			var d = proie.Location - e.Location;
			var lx = d.X == 0 ? 0 : d.X / System.Math.Abs(d.X);
			var ly = d.Y == 0 ? 0 : d.Y / System.Math.Abs(d.Y);
			var cible = proie.Location + new CVec(2 * lx, 2 * ly);
			return world.Map.Contains(cible) ? cible : proie.Location;
		}

		Actor ChoisirProie(Actor e, Mobile mobile)
		{
			var crushes = mobile.Locomotor.Info.Crushes;
			return world.FindActorsInCircle(e.CenterPosition, WDist.FromCells(Info.Rayon))
				.Where(a => a != e && !a.IsDead && a.IsInWorld && player.RelationshipWith(a.Owner) == PlayerRelationship.Enemy
					&& AIUtilsCA.Connu(player, a) && a.TraitsImplementing<ICrushable>().Any(c => c.CrushableBy(a, e, crushes))
					&& mobile.PathFinder.PathExistsForLocomotor(mobile.Locomotor, e.Location, a.Location))
				.OrderByDescending(a => a.Info.TraitInfoOrDefault<ValuedInfo>()?.Cost ?? 0)
				.ThenBy(a => (a.CenterPosition - e.CenterPosition).HorizontalLengthSquared)
				.FirstOrDefault();
		}
	}
}
