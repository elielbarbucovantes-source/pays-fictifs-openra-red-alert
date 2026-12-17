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
	// L'IA et la Semelle céleste (Fétichistan). La cale et les ateliers sont bâtis par le
	// BaseBuilderBotModuleCA ; ce module s'occupe de la Semelle une fois sortie :
	//  1. en vol et au repos : elle part se poser en base avancée, sur une zone libre de 5×5 cases
	//     à mi-chemin (Avancee %) entre sa base et le bâtiment ennemi le plus proche. Elle y
	//     produit, répare, ravitaille l'aviation et tire de ses railguns (automatiques) ;
	//  2. posée : elle achète ses modules (bouclier d'énergie d'abord, puis hangar agrandi) dès que
	//     l'argent le permet.
	// Elle n'entre dans aucune escouade (ExcludeFromSquadsTypes du SquadManager).
	[TraitLocation(SystemActors.Player)]
	[Desc("AI use of the Semelle céleste: lands it as a forward base and buys its modules.")]
	public class SemelleBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two checks.")]
		public readonly int ScanInterval = 50;

		[ActorReference]
		[Desc("Flying form (with Transforms into the landed form).")]
		public readonly string Volante = "semelle.celeste";

		[ActorReference]
		[Desc("Landed form (with ModulesSemelle).")]
		public readonly string Posee = "semelle.celeste.posee";

		[Desc("Buildings counted as the home base (first found wins).")]
		public readonly HashSet<string> Maison = new() { "cale.semelle", "fact" };

		[Desc("Where to land, in percent of the way from home to the closest enemy building.")]
		public readonly int Avancee = 40;

		[Desc("Search radius for a landing spot around the wanted point (cells).")]
		public readonly int RayonPose = 14;

		[Desc("Modules to buy, in order (indexes in ModulesSemelle).")]
		public readonly int[] OrdreModules = { 1, 0 };

		[Desc("Cash kept on top of a module's price.")]
		public readonly int Reserve = 1500;

		public override object Create(ActorInitializer init) { return new SemelleBotModule(init.Self, this); }
	}

	public class SemelleBotModule : ConditionalTrait<SemelleBotModuleInfo>, IBotTick
	{
		readonly World world;
		readonly Player player;
		readonly Dictionary<Actor, CPos> destinations = new();
		readonly Dictionary<Actor, int> echecs = new();
		int ticks;

		TransformsInfo transforms;
		ActorInfo infoPosee;
		BuildingInfo batPosee;

		public SemelleBotModule(Actor self, SemelleBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		protected override void Created(Actor self)
		{
			if (world.Map.Rules.Actors.TryGetValue(Info.Volante, out var volante))
				transforms = volante.TraitInfoOrDefault<TransformsInfo>();
			if (transforms != null && world.Map.Rules.Actors.TryGetValue(transforms.IntoActor, out infoPosee))
				batPosee = infoPosee.TraitInfoOrDefault<BuildingInfo>();

			base.Created(self);
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Semelle céleste", () => BotTickProtege(bot));
		}

		void BotTickProtege(IBot bot)
		{
			if (IsTraitDisabled || batPosee == null || --ticks > 0)
				return;

			ticks = Info.ScanInterval;

			foreach (var a in world.Actors.Where(a => a.Owner == player && !a.IsDead && a.IsInWorld).ToList())
			{
				if (a.Info.Name == Info.Volante)
					Piloter(bot, a);
				else if (a.Info.Name == Info.Posee)
					AcheterModules(bot, a);
			}

			foreach (var mort in destinations.Keys.Where(a => a.IsDead || a.Disposed).ToList())
			{
				destinations.Remove(mort);
				echecs.Remove(mort);
			}
		}

		// En vol, un aéronef sans ordre n'est jamais « au repos » : il tourne en attente (FlyIdle).
		static bool EnAttente(Actor a)
		{
			var act = a.CurrentActivity;
			return act == null || act.GetType().Name == "FlyIdle";
		}

		void Piloter(IBot bot, Actor semelle)
		{
			if (!EnAttente(semelle))
				return;

			if (destinations.TryGetValue(semelle, out var dest))
			{
				if (semelle.Location == dest)
				{
					var t = semelle.TraitsImplementing<Transforms>().FirstOrDefault(x => !x.IsTraitDisabled);
					if (t != null && t.CanDeploy())
					{
						bot.QueueOrder(new Order("DeployTransform", semelle, false));
						return;
					}

					// Place prise entre-temps : on en cherche une autre, un peu plus près de la base.
					destinations.Remove(semelle);
					echecs[semelle] = echecs.GetValueOrDefault(semelle) + 1;
				}
				else
				{
					// Trajet interrompu : on repart.
					bot.QueueOrder(new Order("Move", semelle, Target.FromCell(world, dest), false));
					return;
				}
			}

			var spot = ChoisirPlace(semelle);
			if (spot == null)
				return;

			destinations[semelle] = spot.Value;
			bot.QueueOrder(new Order("Move", semelle, Target.FromCell(world, spot.Value), false));
		}

		CPos? ChoisirPlace(Actor semelle)
		{
			var maison = world.Actors.FirstOrDefault(a => a.Owner == player && !a.IsDead && a.IsInWorld && Info.Maison.Contains(a.Info.Name));
			var depart = maison?.Location ?? semelle.Location;

			var ennemi = world.ActorsHavingTrait<Building>()
				.Where(a => !a.IsDead && a.IsInWorld && player.RelationshipWith(a.Owner) == PlayerRelationship.Enemy
					&& !a.Info.HasTraitInfo<LineBuildInfo>() && AIUtilsCA.Connu(player, a))
				.ClosestTo(world.Map.CenterOfCell(depart));

			// Chaque échec rapproche la place visée de la base.
			var avancee = System.Math.Max(0, Info.Avancee - 10 * echecs.GetValueOrDefault(semelle));
			var vise = depart;
			if (ennemi != null)
			{
				var d = ennemi.Location - depart;
				vise = depart + new CVec(d.X * avancee / 100, d.Y * avancee / 100);
			}

			foreach (var c in world.Map.FindTilesInAnnulus(vise, 0, Info.RayonPose).OrderBy(c => (c - vise).LengthSquared))
			{
				var coin = c + transforms.Offset;
				if (world.Map.Contains(coin) && world.CanPlaceBuilding(coin, infoPosee, batPosee, semelle))
					return c;
			}

			return null;
		}

		void AcheterModules(IBot bot, Actor posee)
		{
			var modules = posee.TraitOrDefault<ModulesSemelle>();
			if (modules == null)
				return;

			var argent = player.PlayerActor.Trait<PlayerResources>().GetCashAndResources();
			foreach (var i in Info.OrdreModules)
			{
				if (i >= modules.Etat.Length || !modules.PeutAcheter(i))
					continue;

				if (argent >= modules.Info.Costs[i] + Info.Reserve)
					bot.QueueOrder(new Order(ModulesSemelle.OrderAcheter, posee, false) { ExtraData = (uint)i });

				// Un module à la fois, dans l'ordre.
				return;
			}
		}
	}
}
