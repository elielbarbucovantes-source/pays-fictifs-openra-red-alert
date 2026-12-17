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
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// L'IA et l'ingénieur CPC. Un ingénieur au plus, produit seulement quand il a du travail, qui fait
	// dans l'ordre :
	//  1. Pont vers l'ennemi, quand aucun ennemi n'est joignable par la terre : le passage le plus
	//     court et le plus sûr entre sa rive et une rive d'où l'on atteint l'ennemi (une île
	//     intermédiaire plus proche de l'ennemi à défaut). Un pont coupé est complété.
	//  2. Béton, quand la base manque de place : un carré d'eau au bord de la base, à l'écart de ses
	//     chantiers navals (les navires doivent pouvoir sortir).
	//  3. Pont fortifié : les ponts qu'elle a construits vers l'ennemi, quand elle en a les moyens.
	// Les travées abîmées sont réparées. L'ingénieur rentre à la base entre deux chantiers.
	// Comme le reste de l'IA, elle ne triche pas : elle connaît la carte et les bâtiments ennemis
	// (comme le module de débarquement), rien d'autre.
	[TraitLocation(SystemActors.Player)]
	[Desc("AI use of the CPC engineer: bridges towards an enemy cut off by water, concrete when the base",
		"lacks room, fortified bridges, bridge repairs.")]
	public class PontsCPCBotModuleInfo : ConditionalTraitInfo
	{
		[Desc("Ticks between two checks.")]
		public readonly int ScanInterval = 200;

		[ActorReference]
		[Desc("CPC engineer actor type.")]
		public readonly string EngineerType = "ingenieur.cpc";

		[Desc("Locomotor used to decide whether an enemy can be reached by land.")]
		public readonly string GroundLocomotor = "foot";

		[Desc("No engineer before this game time (ticks).")]
		public readonly int DelaiDebut = 1500;

		[Desc("Search radius around the base for bridge starts (cells).")]
		public readonly int RayonRecherche = 64;

		[Desc("Maximum number of bridges the AI builds in a game (rebuilding one does not count).")]
		public readonly int PontsMax = 4;

		[Desc("Cash needed to start a bridge.")]
		public readonly int ArgentPont = 800;

		[Desc("Radius around the base where free building room is counted (cells).")]
		public readonly int RayonBase = 12;

		[Desc("Terrain types the base buildings can be placed on (the concrete is one of them).")]
		public readonly HashSet<string> TerrainsConstructibles = new() { "Clear", "Road" };

		[Desc("The base lacks room below this many free buildable cells.")]
		public readonly int PlaceMinimale = 40;

		[Desc("Side of the concreted squares (cells).")]
		public readonly int CoteBeton = 4;

		[Desc("Maximum number of cells the AI concretes in a game.")]
		public readonly int BetonMax = 64;

		[Desc("Cash needed to concrete a square.")]
		public readonly int ArgentBeton = 2000;

		[Desc("No concrete within this many cells of an own naval production building.")]
		public readonly int DistanceChantierNaval = 5;

		[Desc("Cash needed, on top of the price, to fortify a bridge.")]
		public readonly int ArgentFortification = 3000;

		[Desc("Cash needed to repair the bridges.")]
		public readonly int ArgentReparation = 300;

		[Desc("Enemy defenses within this many cells of a bridge end make it less attractive.")]
		public readonly int RayonDefenses = 10;

		public override object Create(ActorInitializer init) { return new PontsCPCBotModule(init.Self, this); }
	}

	public class PontsCPCBotModule : ConditionalTrait<PontsCPCBotModuleInfo>, IBotTick
	{
		enum Tache { Aucune, Pont, Beton, Fortifier }

		sealed class Chantier
		{
			public Tache Tache;
			public CPos A, B;
			public int Essais;
		}

		readonly World world;
		readonly Player player;

		IPathFinder pathFinder;
		Locomotor pied;
		ReseauPontsCPC reseau;
		IngenieurCPCInfo infoIngenieur;
		HashSet<byte> terrainsConstructibles;

		// Ponts construits par l'IA (tracé) ; tracés et carrés abandonnés.
		readonly List<(CPos A, CPos B)> ponts = new();
		readonly HashSet<(CPos, CPos)> abandonnes = new();
		Chantier chantier;
		Actor ingenieur;
		int ticks, betonPose, attenteProduction, attenteRecherche;

		public PontsCPCBotModule(Actor self, PontsCPCBotModuleInfo info)
			: base(info)
		{
			world = self.World;
			player = self.Owner;
		}

		protected override void Created(Actor self)
		{
			pathFinder = world.WorldActor.Trait<IPathFinder>();
			pied = world.WorldActor.TraitsImplementing<Locomotor>().FirstOrDefault(l => l.Info.Name == Info.GroundLocomotor);
			reseau = world.WorldActor.TraitOrDefault<ReseauPontsCPC>();
			world.Map.Rules.Actors.TryGetValue(Info.EngineerType, out var ai);
			infoIngenieur = ai?.TraitInfoOrDefault<IngenieurCPCInfo>();

			var terrain = world.Map.Rules.TerrainInfo;
			terrainsConstructibles = new HashSet<byte>();
			for (var i = 0; i < terrain.TerrainTypes.Length; i++)
				if (Info.TerrainsConstructibles.Contains(terrain.TerrainTypes[i].Type))
					terrainsConstructibles.Add((byte)i);

			base.Created(self);
		}

		void IBotTick.BotTick(IBot bot)
		{
			AIUtilsCA.Securise(bot, "Ponts CPC", () => BotTickProtege(bot));
		}

		void BotTickProtege(IBot bot)
		{
			if (IsTraitDisabled || reseau == null || infoIngenieur == null || pied == null || --ticks > 0)
				return;

			ticks = Info.ScanInterval;
			if (world.WorldTick < Info.DelaiDebut)
				return;

			var maison = Maison();
			if (maison == null)
				return;

			Reparer(bot);

			if (ingenieur != null && (ingenieur.IsDead || !ingenieur.IsInWorld || ingenieur.Owner != player))
				ingenieur = null;

			ingenieur ??= world.ActorsHavingTrait<IngenieurCPC>()
				.FirstOrDefault(a => a.Owner == player && !a.IsDead && a.IsInWorld);

			// Chantier en cours : l'ingénieur y travaille ; terminé ou impossible, on passe au suivant.
			if (chantier != null && !ChantierValable(chantier))
				chantier = null;

			if (chantier != null && ingenieur != null && !ingenieur.IsIdle)
				return;

			if (chantier != null && ingenieur != null && ingenieur.IsIdle && ++chantier.Essais > 3)
			{
				// Trois fois repris sans aboutir (accès impossible, chantier sous le feu…) : abandonné.
				AIUtilsCA.BotDebug("{0}: chantier CPC {1} abandonné", player, chantier.Tache);
				abandonnes.Add((chantier.A, chantier.B));
				chantier = null;
			}

			chantier ??= ChoisirChantier(maison.Value);
			if (chantier == null)
			{
				// Rien à faire : l'ingénieur rentre se mettre à l'abri.
				if (ingenieur != null && ingenieur.IsIdle && (ingenieur.Location - maison.Value).LengthSquared > 64)
					bot.QueueOrder(new Order("Move", ingenieur, Target.FromCell(world, maison.Value), false));

				return;
			}

			if (ingenieur == null)
			{
				Produire(bot);
				return;
			}

			if (!ingenieur.IsIdle)
				return;

			var cash = player.PlayerActor.Trait<PlayerResources>();
			string ordre;
			uint extra = 0;
			switch (chantier.Tache)
			{
				case Tache.Pont:
					ordre = IngenieurCPC.OrdrePont;
					if (!ponts.Contains((chantier.A, chantier.B)))
						ponts.Add((chantier.A, chantier.B));
					break;
				case Tache.Beton:
					ordre = IngenieurCPC.OrdreBeton;
					break;
				default:
					ordre = IngenieurCPC.OrdreAmeliorer;
					extra = 2;
					break;
			}

			AIUtilsCA.BotDebug("{0}: ingénieur CPC, {1} de {2} à {3} ({4} $)", player, chantier.Tache, chantier.A, chantier.B, cash.Cash + cash.Resources);
			bot.QueueOrder(new Order(ordre, ingenieur, Target.FromCell(world, chantier.B), false) { ExtraLocation = chantier.A, ExtraData = extra });
		}

		// Centre de la base : le plus ancien chantier de construction, sinon le plus ancien bâtiment.
		CPos? Maison()
		{
			var batiments = world.ActorsHavingTrait<Building>()
				.Where(a => a.Owner == player && !a.IsDead && a.IsInWorld && !a.Info.HasTraitInfo<LineBuildInfo>()
					&& !a.Info.HasTraitInfo<TraveePontCPCInfo>())
				.OrderBy(a => a.ActorID)
				.ToList();

			var chantierConstruction = batiments.FirstOrDefault(a => a.Info.HasTraitInfo<BaseBuildingInfo>()) ?? batiments.FirstOrDefault();
			return chantierConstruction?.Location;
		}

		int Argent()
		{
			var r = player.PlayerActor.Trait<PlayerResources>();
			return r.Cash + r.Resources;
		}

		bool Joignable(CPos a, CPos b) { return pathFinder.PathExistsForLocomotor(pied, a, b); }

		List<Actor> Ennemis()
		{
			return world.ActorsHavingTrait<Building>()
				.Where(a => !a.IsDead && a.IsInWorld && player.RelationshipWith(a.Owner) == PlayerRelationship.Enemy
					&& !a.Owner.NonCombatant && !a.Info.HasTraitInfo<LineBuildInfo>() && !a.Info.HasTraitInfo<TraveePontCPCInfo>()
					&& AIUtilsCA.Connu(player, a))
				.ToList();
		}

		bool ChantierValable(Chantier c)
		{
			switch (c.Tache)
			{
				case Tache.Pont:
					return reseau.TraceePont(c.A, c.B, infoIngenieur.LongueurMax) != null;
				case Tache.Beton:
					return IngenieurCPC.Rectangle(c.A, c.B, infoIngenieur.BetonMax).Any(reseau.PeutBetonner);
				default:
					return reseau.PontRelie(c.B, player).Any(t => t.PeutAmeliorer(NiveauPont.Fortifie));
			}
		}

		Chantier ChoisirChantier(CPos maison)
		{
			var cash = Argent();
			var ennemis = Ennemis();

			// 1. Ennemi hors d'atteinte par la terre : un pont.
			if (ennemis.Count > 0 && !ennemis.Any(e => Joignable(maison, e.Location)) && cash >= Info.ArgentPont)
			{
				if (attenteRecherche > 0)
					attenteRecherche--;
				else
				{
					var p = ChercherPont(maison, ennemis);
					if (p != null)
						return p;

					// Rien de possible pour l'instant (mer trop large…) : on ne recherche pas à chaque fois.
					attenteRecherche = 10;
				}
			}

			// 2. Base à l'étroit : du béton.
			if (cash >= Info.ArgentBeton && betonPose < Info.BetonMax && PlaceLibre(maison) < Info.PlaceMinimale)
			{
				var b = ChercherBeton(maison);
				if (b != null)
					return b;
			}

			// 3. Ponts construits vers l'ennemi : fortifiés.
			foreach (var (a, b) in ponts)
			{
				var travees = TraveesDuTrace(a, b);
				var aFortifier = travees.Where(t => t.PeutAmeliorer(NiveauPont.Fortifie)).ToList();
				if (aFortifier.Count == 0 || abandonnes.Contains((a, aFortifier[0].Self.Location)))
					continue;

				if (cash < Info.ArgentFortification + aFortifier.Count * infoIngenieur.CoutFortifie)
					break;

				return new Chantier { Tache = Tache.Fortifier, A = aFortifier[0].Self.Location, B = aFortifier[0].Self.Location };
			}

			return null;
		}

		List<TraveePontCPC> TraveesDuTrace(CPos a, CPos b)
		{
			return AguilaBridgePower.Line(a, b)
				.Select(reseau.TraveeEn)
				.Where(t => t != null && t.Self.Owner == player)
				.ToList();
		}

		// --- Ponts --------------------------------------------------------

		static readonly CVec[] Cardinaux = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };

		Chantier ChercherPont(CPos maison, List<Actor> ennemis)
		{
			// Un pont qu'elle a déjà construit et qui a été coupé : on le complète d'abord.
			foreach (var (a, b) in ponts)
				if (!abandonnes.Contains((a, b)) && reseau.TraceePont(a, b, infoIngenieur.LongueurMax) != null && Joignable(maison, a))
					return new Chantier { Tache = Tache.Pont, A = a, B = b };

			if (ponts.Count >= Info.PontsMax)
				return null;

			// Une poignée de bâtiments ennemis, les plus proches, servent de repères.
			var reperes = ennemis.OrderBy(e => (e.Location - maison).LengthSquared).Take(4).Select(e => e.Location).ToList();
			int DistanceEnnemi(CPos c) => reperes.Min(r => (int)Math.Sqrt((r - c).LengthSquared));

			var map = world.Map;
			var r2 = Info.RayonRecherche * Info.RayonRecherche;
			var departs = new List<CPos>();
			for (var y = maison.Y - Info.RayonRecherche; y <= maison.Y + Info.RayonRecherche; y++)
			{
				for (var x = maison.X - Info.RayonRecherche; x <= maison.X + Info.RayonRecherche; x++)
				{
					var c = new CPos(x, y);
					if ((c - maison).LengthSquared > r2 || !map.Contains(c) || !reseau.EstRive(c))
						continue;

					if (Cardinaux.Any(v => reseau.PeutPonter(c + v)))
						departs.Add(c);
				}
			}

			// Rive la plus proche de l'ennemi qu'on peut déjà atteindre (pour juger un saut d'île en île).
			var regionMaison = departs.Where(c => Joignable(maison, c)).ToList();
			if (regionMaison.Count == 0)
				return null;

			var meilleureDistance = regionMaison.Min(DistanceEnnemi);

			Chantier meilleur = null;
			var meilleurScore = int.MaxValue;
			var meilleurRelie = false;
			foreach (var depart in regionMaison)
			{
				foreach (var v in Cardinaux)
				{
					var arrivee = ArriveePont(depart, v);
					if (arrivee == null || abandonnes.Contains((depart, arrivee.Value)) || Joignable(maison, arrivee.Value))
						continue;

					var trace = reseau.TraceePont(depart, arrivee.Value, infoIngenieur.LongueurMax);
					if (trace == null || trace.Any(reseau.Encombree))
						continue;

					var relie = reperes.Any(r => Joignable(arrivee.Value, r));
					var distance = DistanceEnnemi(arrivee.Value);

					// Saut vers une île : seulement s'il rapproche nettement de l'ennemi.
					if (!relie && (meilleurRelie || distance > meilleureDistance - 6))
						continue;

					var defenses = DefensesPres(arrivee.Value) + DefensesPres(depart);
					var score = 12 * trace.Count + (int)Math.Sqrt((depart - maison).LengthSquared) + distance / 2 + 20 * defenses;
					if ((relie && !meilleurRelie) || score < meilleurScore)
					{
						meilleur = new Chantier { Tache = Tache.Pont, A = depart, B = arrivee.Value };
						meilleurScore = score;
						meilleurRelie = relie;
					}
				}
			}

			if (meilleur != null)
				AIUtilsCA.BotDebug("{0}: pont CPC prévu de {1} à {2} ({3})", player, meilleur.A, meilleur.B, meilleurRelie ? "vers l'ennemi" : "vers une île");

			return meilleur;
		}

		// Autre rive en ligne droite depuis une rive (eau ou travées entre les deux).
		CPos? ArriveePont(CPos depart, CVec sens)
		{
			for (var k = 1; k <= infoIngenieur.LongueurMax + 1; k++)
			{
				var c = depart + sens * k;
				if (!world.Map.Contains(c))
					return null;

				if (reseau.PeutPonter(c) || reseau.APont(c))
					continue;

				return k >= 2 && reseau.EstRive(c) ? c : null;
			}

			return null;
		}

		int DefensesPres(CPos c)
		{
			var r2 = Info.RayonDefenses * Info.RayonDefenses;
			return world.ActorsHavingTrait<Armament>()
				.Count(a => !a.IsDead && a.IsInWorld && a.Info.HasTraitInfo<BuildingInfo>()
					&& player.RelationshipWith(a.Owner) == PlayerRelationship.Enemy && (a.Location - c).LengthSquared <= r2
					&& AIUtilsCA.Connu(player, a));
		}

		// --- Béton --------------------------------------------------------

		int PlaceLibre(CPos maison)
		{
			var map = world.Map;
			var influence = world.WorldActor.Trait<BuildingInfluence>();
			var libres = 0;
			var r = Info.RayonBase;
			for (var y = maison.Y - r; y <= maison.Y + r; y++)
			{
				for (var x = maison.X - r; x <= maison.X + r; x++)
				{
					var c = new CPos(x, y);
					if (map.Contains(c) && (c - maison).LengthSquared <= r * r
						&& terrainsConstructibles.Contains(map.GetTerrainIndex(c)) && !influence.AnyBuildingAt(c))
						libres++;
				}
			}

			return libres;
		}

		Chantier ChercherBeton(CPos maison)
		{
			var map = world.Map;
			var n = Info.CoteBeton;
			var r = Info.RayonBase + 2;
			var chantiersNavals = world.ActorsHavingTrait<Production>()
				.Where(a => a.Owner == player && !a.IsDead && a.Info.HasTraitInfo<BuildingInfo>()
					&& a.Info.TraitInfo<BuildingInfo>().TerrainTypes.Contains("Water"))
				.Select(a => a.Location)
				.ToList();

			var d2 = Info.DistanceChantierNaval * Info.DistanceChantierNaval;
			Chantier meilleur = null;
			var meilleurScore = int.MaxValue;
			for (var y = maison.Y - r; y <= maison.Y + r; y++)
			{
				for (var x = maison.X - r; x <= maison.X + r; x++)
				{
					var a = new CPos(x, y);
					var b = a + new CVec(n - 1, n - 1);
					if (abandonnes.Contains((a, b)))
						continue;

					var cells = IngenieurCPC.Rectangle(a, b, n);
					if (!cells.All(c => reseau.PeutBetonner(c) && !reseau.Encombree(c)))
						continue;

					// Collé à la terre de la base, pour que l'ingénieur l'atteigne et qu'on y bâtisse.
					var touche = cells.Any(c => Cardinaux.Any(v => map.Contains(c + v) && terrainsConstructibles.Contains(map.GetTerrainIndex(c + v))
						&& Joignable(maison, c + v)));

					if (!touche || cells.Any(c => chantiersNavals.Any(s => (s - c).LengthSquared <= d2)))
						continue;

					var score = (a + new CVec(n / 2, n / 2) - maison).LengthSquared;
					if (score < meilleurScore)
					{
						meilleur = new Chantier { Tache = Tache.Beton, A = a, B = b };
						meilleurScore = score;
					}
				}
			}

			if (meilleur != null)
				betonPose += n * n;

			return meilleur;
		}

		// --- Production et réparations -------------------------------------

		void Produire(IBot bot)
		{
			if (attenteProduction > 0)
			{
				attenteProduction--;
				return;
			}

			var type = world.Map.Rules.Actors[Info.EngineerType];
			var file = type.TraitInfo<BuildableInfo>().Queue.FirstOrDefault() ?? "";
			foreach (var q in AIUtils.FindQueues(player, file))
			{
				if (q.AllQueued().Any(i => i.Item == Info.EngineerType))
					return;

				if (!q.BuildableItems().Any(b => b.Name == Info.EngineerType))
					continue;

				AIUtilsCA.BotDebug("{0}: produit un ingénieur CPC", player);
				bot.QueueOrder(Order.StartProduction(q.Actor, Info.EngineerType, 1));

				// Pas de nouvelle commande avant qu'il ait eu le temps de sortir.
				attenteProduction = 6;
				return;
			}
		}

		void Reparer(IBot bot)
		{
			if (Argent() < Info.ArgentReparation)
				return;

			foreach (var a in world.ActorsHavingTrait<TraveePontCPC>())
			{
				if (a.Owner != player || a.IsDead || !a.IsInWorld || a.GetDamageState() == DamageState.Undamaged)
					continue;

				var rb = a.TraitOrDefault<RepairableBuilding>();
				if (rb != null && !rb.IsTraitDisabled && !rb.Repairers.Contains(player))
					bot.QueueOrder(new Order("RepairBuilding", player.PlayerActor, Target.FromActor(a), false));
			}
		}
	}
}
