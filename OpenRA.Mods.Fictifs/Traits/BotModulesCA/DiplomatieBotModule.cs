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
	// L'IA et la paix. L'ambassade est bâtie par le BaseBuilderBotModuleCA (PriorityTypes) ; ce module :
	//  1. forme un ambassadeur dès qu'une ambassade est vide, et l'y fait entrer ;
	//  2. après PremiereProposition, propose un cessez-le-feu à l'ennemi le plus fort, si elle n'a pas
	//     nettement l'avantage sur lui. Plus elle est faible, plus la trêve demandée est longue.
	// Elle suit les mêmes règles qu'un joueur : sans ambassadeur dans l'ambassade, pas de proposition.
	// La réponse aux propositions reçues est dans Diplomatie.DecisionIA.
	[TraitLocation(SystemActors.Player)]
	[Desc("AI diplomacy: trains an ambassador, puts it in the embassy and proposes ceasefires.")]
	public class DiplomatieBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two checks.")]
		public readonly int ScanInterval = 50;

		[ActorReference]
		public readonly string AmbassadeurType = "ambassadeur";

		[Desc("No proposal before this time (ticks). 10500: 7 minutes.")]
		public readonly int PremiereProposition = 10500;

		[Desc("Proposes a ceasefire if its army is worth at most this percentage of the enemy's.")]
		public readonly int SeuilArmee = 110;

		[Desc("Delay (ticks) between two proposals, whoever the enemy is.")]
		public readonly int Intervalle = 1500;

		[Desc("Delay (ticks) before asking the same enemy again, after a proposal or the end of a ceasefire.")]
		public readonly int IntervalleMemeEnnemi = 7500;

		public override object Create(ActorInitializer init) { return new DiplomatieBotModule(init.Self, this); }
	}

	public class DiplomatieBotModule : ConditionalTrait<DiplomatieBotModuleInfo>, IBotTick
	{
		readonly World world;
		readonly Player player;
		readonly Dictionary<Player, int> derniers = new();
		int prochaine;
		int ticks;

		public DiplomatieBotModule(Actor self, DiplomatieBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Diplomatie", () => BotTickProtege(bot));
		}

		void BotTickProtege(IBot bot)
		{
			if (IsTraitDisabled || --ticks > 0)
				return;

			ticks = Info.ScanInterval;
			if (Ambassade.Occupee(player))
				Proposer(bot);
			else
				InstallerAmbassadeur(bot);
		}

		void InstallerAmbassadeur(IBot bot)
		{
			var ambassade = world.ActorsWithTrait<Ambassade>()
				.Select(a => a.Actor)
				.FirstOrDefault(a => a.Owner == player && !a.IsDead && a.IsInWorld);
			if (ambassade == null)
				return;

			var ambassadeur = world.Actors.FirstOrDefault(a => a.Owner == player && !a.IsDead && a.IsInWorld
				&& a.Info.Name == Info.AmbassadeurType);
			if (ambassadeur != null)
			{
				if (ambassadeur.IsIdle)
					bot.QueueOrder(new Order("EnterTransport", ambassadeur, Target.FromActor(ambassade), false));

				return;
			}

			var type = world.Map.Rules.Actors[Info.AmbassadeurType].TraitInfo<BuildableInfo>().Queue.First();
			var files = AIUtils.FindQueues(player, type).ToList();
			if (files.Any(q => q.AllQueued().Any(i => i.Item == Info.AmbassadeurType)))
				return;

			// Mis à la suite de l'unité en cours : les files d'une IA ne sont presque jamais vides.
			var file = files.FirstOrDefault(q => q.BuildableItems().Any(b => b.Name == Info.AmbassadeurType));
			if (file != null)
				bot.QueueOrder(Order.StartProduction(file.Actor, Info.AmbassadeurType, 1));
		}

		static int Armee(Player p) { return p.PlayerActor.TraitOrDefault<PlayerStatistics>()?.ArmyValue ?? 0; }

		void Proposer(IBot bot)
		{
			var diplomatie = world.WorldActor.TraitOrDefault<Diplomatie>();
			if (diplomatie == null)
				return;

			var maintenant = world.WorldTick;
			foreach (var p in diplomatie.Autres(player))
				if (diplomatie.EnTreve(player, p))
					derniers[p] = maintenant;

			if (maintenant < Info.PremiereProposition || maintenant < prochaine)
				return;

			long armee = Armee(player);
			var ennemi = diplomatie.Autres(player)
				.Where(p => diplomatie.PeutProposerTreve(player, p) && Armee(p) > 0
					&& armee * 100 <= (long)Armee(p) * Info.SeuilArmee
					&& (!derniers.TryGetValue(p, out var t) || maintenant - t >= Info.IntervalleMemeEnnemi))
				.MaxByOrDefault(Armee);
			if (ennemi == null)
				return;

			// Durées triées de la plus courte à la plus longue.
			var durees = diplomatie.Info.Durees;
			var rapport = armee * 100 / Armee(ennemi);
			var choix = rapport < 50 ? durees.Length - 1 : rapport < 80 ? durees.Length / 2 : 0;

			derniers[ennemi] = maintenant;
			prochaine = maintenant + Info.Intervalle;
			bot.QueueOrder(Diplomatie.Ordre(player, ennemi, "treve-proposer", durees[choix]));
		}
	}
}
