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
using OpenRA.Graphics;
using OpenRA.Mods.Common.Pathfinder;
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Ponts et bétonnage du Corps des ponts et chaussées (ingénieur CPC).
	//
	// - Chaque travée de pont est un acteur (TraveePontCPC) enregistré ici par case. Tant qu'une
	//   travée occupe la case, son terrain est « Bridge » (praticable) ; quand la dernière disparaît,
	//   le terrain d'origine revient et les unités terrestres qui s'y trouvaient se noient.
	//   (On n'utilise pas ChangesTerrain : lors d'une amélioration, la nouvelle travée est créée avant
	//   que l'ancienne soit retirée, et ChangesTerrain remettrait l'eau sous la nouvelle.)
	// - Bétonner une case d'eau la transforme pour de bon en dalle (terrain « Road » : constructible,
	//   praticable). La dalle est dessinée par-dessus l'eau, avec un quai le long de l'eau et une
	//   bordure contre la terre (81 images selon les voisins, tools/beton_cpc.py), et en gris sur la
	//   minicarte.
	[TraitLocation(SystemActors.World)]
	[Desc("Bridges and concrete of the CPC engineer (" + nameof(IngenieurCPC) + "): bridge segment registry,",
		"terrain under the segments, drowning when a segment is destroyed, concreting water cells.")]
	public class ReseauPontsCPCInfo : TraitInfo
	{
		[Desc("Terrain types a bridge can span and that can be concreted.")]
		public readonly HashSet<string> WaterTypes = new() { "Water", "River" };

		[Desc("Terrain types a bridge can start from or end on (river banks).")]
		public readonly HashSet<string> BankTypes = new() { "Clear", "Road", "Rough", "Beach", "Ore", "Gems", "Bridge" };

		[Desc("Terrain type under a bridge segment.")]
		public readonly string BridgeTerrainType = "Bridge";

		[Desc("Terrain type of a concreted cell.")]
		public readonly string ConcreteTerrainType = "Road";

		[Desc("Image holding the concrete sprites: 81 frames, indexed by the neighbours",
			"(north + 3 × east + 9 × south + 27 × west; 0 = concrete, 1 = land, 2 = water or bridge).")]
		public readonly string ConcreteImage = "beton.cpc";

		[SequenceReference(nameof(ConcreteImage))]
		public readonly string ConcreteSequence = "dalle";

		[PaletteReference]
		public readonly string ConcretePalette = "terrain";

		[Desc("Color of the concrete on the minimap.")]
		public readonly Color ConcreteRadarColor = Color.FromArgb(0x8C, 0x8A, 0x82);

		[Desc("Damage types used to kill the units that drown when a bridge segment is destroyed.")]
		public readonly BitSet<DamageType> DrownDamageTypes = default;

		public override object Create(ActorInitializer init) { return new ReseauPontsCPC(init.Self, this); }
	}

	public class ReseauPontsCPC : IWorldLoaded, IRenderOverlay, ITickRender, INotifyActorDisposing, IRadarTerrainLayer
	{
		public static readonly CVec[] Voisins = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };

		public readonly ReseauPontsCPCInfo Info;
		readonly World world;
		readonly Map map;
		readonly Dictionary<CPos, List<TraveePontCPC>> travees = new();
		readonly Dictionary<CPos, byte> terrainOrigine = new();
		readonly HashSet<byte> eau = new();
		readonly HashSet<byte> rives = new();
		readonly byte terrainPont;

		// Dalles de béton (terrain « Road » posé par-dessus l'eau ; aucun : pas de bétonnage).
		readonly HashSet<CPos> beton = new();
		readonly HashSet<CPos> sale = new();
		readonly byte terrainBeton;
		readonly bool peutBetonner;

		TerrainSpriteLayer rendu;
		ISpriteSequence sequenceBeton;
		PaletteReference paletteBeton;
		bool libere;
		event Action<CPos> CelluleRadarChangee;

		public ReseauPontsCPC(Actor self, ReseauPontsCPCInfo info)
		{
			Info = info;
			world = self.World;
			map = world.Map;

			var terrain = map.Rules.TerrainInfo;
			for (var i = 0; i < terrain.TerrainTypes.Length; i++)
			{
				var type = terrain.TerrainTypes[i].Type;
				if (info.WaterTypes.Contains(type))
					eau.Add((byte)i);

				if (info.BankTypes.Contains(type))
					rives.Add((byte)i);
			}

			terrainPont = terrain.GetTerrainIndex(info.BridgeTerrainType);
			for (var i = 0; i < terrain.TerrainTypes.Length; i++)
			{
				if (terrain.TerrainTypes[i].Type == info.ConcreteTerrainType)
				{
					terrainBeton = (byte)i;
					peutBetonner = true;
				}
			}
		}

		public bool EstBeton(CPos cell) { return beton.Contains(cell); }

		public bool EstEau(CPos cell)
		{
			return map.Contains(cell) && eau.Contains(map.GetTerrainIndex(cell));
		}

		// Case de terre (ou de pont) d'où un pont peut partir.
		public bool EstRive(CPos cell)
		{
			return map.Contains(cell) && rives.Contains(map.GetTerrainIndex(cell));
		}

		public bool APont(CPos cell) { return travees.ContainsKey(cell); }

		public TraveePontCPC TraveeEn(CPos cell)
		{
			return travees.TryGetValue(cell, out var l) ? l.FirstOrDefault(t => !t.Self.IsDead) : null;
		}

		// Navire, épave, mine… : on ne construit pas par-dessus.
		public bool Encombree(CPos cell)
		{
			return world.ActorMap.GetActorsAt(cell).Any(a => !a.IsDead && !a.Info.HasTraitInfo<AircraftInfo>());
		}

		// Case d'eau libre où poser une travée.
		public bool PeutPonter(CPos cell)
		{
			// Cases déjà modifiées par autre chose (Aguila Bridge, îles du Mothership) : on n'y touche pas.
			return EstEau(cell) && map.CustomTerrain[cell] == byte.MaxValue && !travees.ContainsKey(cell);
		}

		public bool PeutBetonner(CPos cell)
		{
			return peutBetonner && PeutPonter(cell);
		}

		public void Betonner(CPos cell)
		{
			if (!PeutBetonner(cell))
				return;

			beton.Add(cell);
			map.CustomTerrain[cell] = terrainBeton;
			Salir(cell);
			CelluleRadarChangee?.Invoke(cell);
		}

		/// <summary>
		/// Pont en ligne droite entre deux cases : les cases d'eau à ponter, depuis la rive. Les travées
		/// déjà là sont enjambées (on complète un pont coupé) et comptent dans la longueur.
		/// Renvoie null si le tracé n'est pas valable (pas de rive au départ, terre au milieu, trop long…).
		/// </summary>
		public List<CPos> TraceePont(CPos a, CPos b, int longueurMax)
		{
			if (!map.Contains(a) || !map.Contains(b) || a == b)
				return null;

			var ligne = AguilaBridgePower.Line(a, b);

			// Départ toujours depuis une rive.
			if (!EstRive(ligne[0]))
			{
				if (!EstRive(ligne[^1]))
					return null;

				ligne.Reverse();
			}

			var eauCells = new List<CPos>();
			var longueur = 0;
			for (var i = 1; i < ligne.Count; i++)
			{
				var c = ligne[i];
				if (PeutPonter(c))
				{
					eauCells.Add(c);
					longueur++;
					continue;
				}

				// Travée existante : enjambée (sauf en bout de tracé, où elle sert d'arrivée).
				if (APont(c) && i < ligne.Count - 1)
				{
					longueur++;
					continue;
				}

				// Seule la dernière case peut être une rive (l'autre berge, ou une travée).
				if (i == ligne.Count - 1 && EstRive(c))
					break;

				return null;
			}

			if (eauCells.Count == 0 || longueur > longueurMax)
				return null;

			return eauCells;
		}

		/// <summary>Travées reliées (par les côtés) à celle de la case, du même propriétaire.</summary>
		public List<TraveePontCPC> PontRelie(CPos cell, Player owner)
		{
			var res = new List<TraveePontCPC>();
			var depart = TraveeEn(cell);
			if (depart == null || depart.Self.Owner != owner)
				return res;

			var vues = new HashSet<CPos> { cell };
			var file = new Queue<CPos>();
			file.Enqueue(cell);
			while (file.Count > 0)
			{
				var c = file.Dequeue();
				var t = TraveeEn(c);
				if (t == null || t.Self.Owner != owner)
					continue;

				res.Add(t);
				foreach (var v in Voisins)
					if (vues.Add(c + v) && TraveeEn(c + v) != null)
						file.Enqueue(c + v);
			}

			return res;
		}

		internal void Ajouter(CPos cell, TraveePontCPC travee)
		{
			if (!travees.TryGetValue(cell, out var liste))
			{
				travees[cell] = liste = new List<TraveePontCPC>();
				terrainOrigine[cell] = map.CustomTerrain[cell];
				map.CustomTerrain[cell] = terrainPont;
				Salir(cell);
			}

			liste.Add(travee);
		}

		internal void Retirer(CPos cell, TraveePontCPC travee)
		{
			if (!travees.TryGetValue(cell, out var liste) || !liste.Remove(travee) || liste.Count > 0)
				return;

			travees.Remove(cell);
			map.CustomTerrain[cell] = terrainOrigine[cell];
			terrainOrigine.Remove(cell);
			Salir(cell);

			var attaquant = travee.DernierAttaquant;
			world.AddFrameEndTask(w => Noyer(cell, attaquant));
		}

		// La travée a disparu : ce qui roulait ou marchait dessus tombe à l'eau.
		void Noyer(CPos cell, Actor attaquant)
		{
			// Remplacée entre-temps (amélioration) : rien à faire.
			if (travees.ContainsKey(cell))
				return;

			var tueur = attaquant != null && !attaquant.IsDead && attaquant.IsInWorld ? attaquant : world.WorldActor;
			foreach (var a in world.ActorMap.GetActorsAt(cell).ToList())
			{
				if (a.IsDead || !a.IsInWorld || a.Info.HasTraitInfo<AircraftInfo>() || !a.Info.HasTraitInfo<IHealthInfo>())
					continue;

				if (a.OccupiesSpace is Mobile mobile)
				{
					if (mobile.Locomotor.MovementCostForCell(cell) == PathGraph.MovementCostForUnreachableCell)
						a.Kill(tueur, Info.DrownDamageTypes);
				}
				else if (a.Info.HasTraitInfo<RailCarInfo>())
					a.Kill(tueur, Info.DrownDamageTypes);
			}
		}

		// --- Rendu des dalles ------------------------------------------------

		// État d'un côté de dalle : 0 = dalle, 1 = terre, 2 = eau ou pont.
		int Voisin(CPos c)
		{
			if (!map.Contains(c) || beton.Contains(c))
				return 0;

			return travees.ContainsKey(c) || EstEau(c) ? 2 : 1;
		}

		void Salir(CPos cell)
		{
			sale.Add(cell);
			foreach (var v in Voisins)
				sale.Add(cell + v);
		}

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr)
		{
			if (!peutBetonner)
				return;

			sequenceBeton = map.Sequences.GetSequence(Info.ConcreteImage, Info.ConcreteSequence);
			var premiere = sequenceBeton.GetSprite(0);
			var vide = new Sprite(premiere.Sheet, Rectangle.Empty, TextureChannel.Alpha);
			rendu = new TerrainSpriteLayer(w, wr, vide, premiere.BlendMode, w.Type != WorldType.Editor);
			paletteBeton = wr.Palette(Info.ConcretePalette);
		}

		void ITickRender.TickRender(WorldRenderer wr, Actor self)
		{
			if (sale.Count == 0 || rendu == null)
				return;

			var faites = new List<CPos>();
			foreach (var c in sale)
			{
				if (!map.Contains(c))
				{
					faites.Add(c);
					continue;
				}

				// Comme les cratères : ce qui change sous le brouillard n'apparaît qu'une fois revu.
				if (world.FogObscures(c))
					continue;

				if (beton.Contains(c))
				{
					var image = 0;
					var facteur = 1;
					foreach (var v in Voisins)
					{
						image += Voisin(c + v) * facteur;
						facteur *= 3;
					}

					rendu.Update(c, sequenceBeton, paletteBeton, image);
				}
				else
					rendu.Clear(c);

				faites.Add(c);
			}

			foreach (var c in faites)
				sale.Remove(c);
		}

		void IRenderOverlay.Render(WorldRenderer wr)
		{
			rendu?.Draw(wr.Viewport);
		}

		void INotifyActorDisposing.Disposing(Actor self)
		{
			if (libere)
				return;

			rendu?.Dispose();
			libere = true;
		}

		event Action<CPos> IRadarTerrainLayer.CellEntryChanged
		{
			add => CelluleRadarChangee += value;
			remove => CelluleRadarChangee -= value;
		}

		bool IRadarTerrainLayer.TryGetTerrainColorPair(MPos uv, out (Color Left, Color Right) value)
		{
			if (beton.Count > 0 && beton.Contains(uv.ToCPos(map)))
			{
				value = (Info.ConcreteRadarColor, Info.ConcreteRadarColor);
				return true;
			}

			value = default;
			return false;
		}
	}
}
