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
using OpenRA.Mods.Common.Graphics;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Fictifs.Activities;
using OpenRA.Orders;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	public enum ModeCPC { Pont, Beton, Ferroviaire, Fortifie }

	[Desc("CPC engineer (Corps des ponts et chaussées). Deploy key: choose cells on the map, then the engineer",
		"builds a bridge over the water, concretes water cells (they become buildable land) or upgrades",
		"one of its owner's bridges into a railway or fortified bridge. Pressing the deploy key again switches mode.",
		"Needs " + nameof(ReseauPontsCPC) + " on the World.")]
	public class IngenieurCPCInfo : TraitInfo, Requires<MobileInfo>
	{
		[ActorReference(typeof(TraveePontCPCInfo))]
		[FieldLoader.Require]
		[Desc("Bridge segment actor (plain bridge).")]
		public readonly string TraveePont = null;

		[Desc("Longest bridge, in water cells.")]
		public readonly int LongueurMax = 16;

		[Desc("Cost of one bridge segment.")]
		public readonly int CoutTravee = 100;

		[Desc("Ticks to build one bridge segment.")]
		public readonly int DelaiTravee = 75;

		[Desc("Largest side of a concreted rectangle, in cells.")]
		public readonly int BetonMax = 8;

		[Desc("Cost of one concreted cell.")]
		public readonly int CoutBeton = 40;

		[Desc("Ticks to concrete one cell.")]
		public readonly int DelaiBeton = 40;

		[Desc("Cost to upgrade one segment to a railway bridge.")]
		public readonly int CoutFerroviaire = 75;

		[Desc("Ticks to upgrade one segment to a railway bridge.")]
		public readonly int DelaiFerroviaire = 50;

		[Desc("Cost to upgrade one segment to a fortified bridge.")]
		public readonly int CoutFortifie = 300;

		[Desc("Ticks to upgrade one segment to a fortified bridge.")]
		public readonly int DelaiFortifie = 100;

		[Desc("Text shown to the owner when the engineer cannot reach the cells to work on.")]
		public readonly string InaccessibleTextNotification = "Ingénieur CPC : chantier inaccessible.";

		[Desc("Text shown to the owner when a bridge is finished.")]
		public readonly string PontTermineTextNotification = "Pont terminé.";

		[VoiceReference]
		public readonly string Voice = "Action";

		[CursorReference]
		public readonly string Cursor = "ability";

		[CursorReference]
		public readonly string BlockedCursor = "generic-blocked";

		public readonly Color TargetLineColor = Color.Gold;

		public readonly Color ProgressColor = Color.Gold;

		public readonly Color TextColor = Color.Gold;

		public override object Create(ActorInitializer init) { return new IngenieurCPC(init.Self, this); }
	}

	public class IngenieurCPC : IIssueOrder, IResolveOrder, IIssueDeployOrder, IOrderVoice, ISelectionBar
	{
		public const string OrdrePont = "CPCPont";
		public const string OrdreBeton = "CPCBeton";
		public const string OrdreAmeliorer = "CPCAmeliorer";

		public readonly IngenieurCPCInfo Info;
		public readonly Sprite Tile;

		// Avancement du travail en cours (barre de sélection), -1 hors travaux.
		public int Progress = -1;
		public int Delai = 1;

		public IngenieurCPC(Actor self, IngenieurCPCInfo info)
		{
			Info = info;
			Tile = DigsCanals.OverlaySprite(self.World, "build-valid").Sprite;
		}

		// Rectangle à bétonner entre deux coins, côtés limités à BetonMax (depuis le premier coin).
		public static List<CPos> Rectangle(CPos a, CPos b, int max)
		{
			var dx = Math.Clamp(b.X - a.X, -(max - 1), max - 1);
			var dy = Math.Clamp(b.Y - a.Y, -(max - 1), max - 1);
			var cells = new List<CPos>();
			for (var y = Math.Min(0, dy); y <= Math.Max(0, dy); y++)
				for (var x = Math.Min(0, dx); x <= Math.Max(0, dx); x++)
					cells.Add(new CPos(a.X + x, a.Y + y));

			return cells;
		}

		IEnumerable<IOrderTargeter> IIssueOrder.Orders { get { yield break; } }

		Order IIssueOrder.IssueOrder(Actor self, IOrderTargeter order, in Target target, bool queued) { return null; }

		// La touche de déploiement ouvre le choix des cases ; la presser de nouveau change de mode.
		Order IIssueDeployOrder.IssueDeployOrder(Actor self, bool queued)
		{
			var world = self.World;
			if (self.Owner != world.LocalPlayer)
				return null;

			if (world.OrderGenerator is ChantierCPCOrderGenerator g)
				g.ModeSuivant();
			else
				world.OrderGenerator = new ChantierCPCOrderGenerator(world, Info);

			return null;
		}

		bool IIssueDeployOrder.CanIssueDeployOrder(Actor self, bool queued) { return true; }

		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			var reseau = self.World.WorldActor.TraitOrDefault<ReseauPontsCPC>();
			if (reseau == null || order.Target.Type != TargetType.Terrain)
				return;

			var fin = self.World.Map.CellContaining(order.Target.CenterPosition);
			switch (order.OrderString)
			{
				case OrdrePont:
				{
					var cells = reseau.TraceePont(order.ExtraLocation, fin, Info.LongueurMax);
					if (cells == null)
						return;

					var d = fin - order.ExtraLocation;
					self.QueueActivity(order.Queued, new ConstruirePontCPC(self, cells, Math.Abs(d.Y) >= Math.Abs(d.X)));
					break;
				}

				case OrdreBeton:
				{
					var cells = Rectangle(order.ExtraLocation, fin, Info.BetonMax).Where(reseau.PeutBetonner).ToList();
					if (cells.Count == 0)
						return;

					self.QueueActivity(order.Queued, new BetonnerCPC(self, cells));
					break;
				}

				case OrdreAmeliorer:
				{
					var niveau = order.ExtraData == 1 ? NiveauPont.Ferroviaire : NiveauPont.Fortifie;
					var travees = reseau.PontRelie(fin, self.Owner).Where(t => t.PeutAmeliorer(niveau)).ToList();
					if (travees.Count == 0)
						return;

					self.QueueActivity(order.Queued, new AmeliorerPontCPC(self, travees.Select(t => t.Self.Location).ToList(), niveau));
					break;
				}

				default:
					return;
			}

			self.ShowTargetLines();
		}

		string IOrderVoice.VoicePhraseForOrder(Actor self, Order order)
		{
			return order.OrderString is OrdrePont or OrdreBeton or OrdreAmeliorer ? Info.Voice : null;
		}

		float ISelectionBar.GetValue()
		{
			return Progress < 0 ? 0 : (float)Progress / Math.Max(1, Delai);
		}

		Color ISelectionBar.GetColor() { return Info.ProgressColor; }

		bool ISelectionBar.DisplayWhenEmpty => false;
	}

	// Choix des cases : pont et béton = appuyer, glisser, relâcher (ou deux clics) ;
	// amélioration = un clic sur le pont. Touche de déploiement : mode suivant. Clic droit : annuler.
	public class ChantierCPCOrderGenerator : IOrderGenerator
	{
		static readonly string[] Noms =
		{
			"Pont : tracer de la rive vers l'autre rive",
			"Bétonner : tracer un rectangle sur l'eau",
			"Pont ferroviaire : cliquer sur un de vos ponts",
			"Pont fortifié : cliquer sur un de vos ponts",
		};

		readonly IngenieurCPCInfo info;
		readonly ReseauPontsCPC reseau;
		readonly (Sprite Sprite, float Alpha) valid, invalid;
		readonly long creation;

		ModeCPC mode = ModeCPC.Pont;
		CPos? start;
		bool pressed;

		public ChantierCPCOrderGenerator(World world, IngenieurCPCInfo info)
		{
			this.info = info;
			reseau = world.WorldActor.TraitOrDefault<ReseauPontsCPC>();
			valid = DigsCanals.OverlaySprite(world, "build-valid");
			invalid = DigsCanals.OverlaySprite(world, "build-invalid");
			creation = Game.RunTime;
		}

		// Plusieurs ingénieurs sélectionnés : une seule pression de touche, un seul changement de mode.
		public void ModeSuivant()
		{
			if (Game.RunTime == creation)
				return;

			mode = (ModeCPC)(((int)mode + 1) % 4);
			start = null;
			pressed = false;
		}

		static IEnumerable<Actor> Ingenieurs(World world)
		{
			return world.Selection.Actors.Where(a => a.IsInWorld && !a.IsDead && a.Owner == world.LocalPlayer
				&& a.Info.HasTraitInfo<IngenieurCPCInfo>());
		}

		bool Amelioration => mode is ModeCPC.Ferroviaire or ModeCPC.Fortifie;

		NiveauPont Niveau => mode == ModeCPC.Ferroviaire ? NiveauPont.Ferroviaire : NiveauPont.Fortifie;

		IEnumerable<Order> IOrderGenerator.Order(World world, CPos cell, int2 worldPixel, MouseInput mi)
		{
			if (mi.Button == MouseButton.Right)
			{
				world.CancelInputMode();
				yield break;
			}

			if (mi.Button != MouseButton.Left || !world.Map.Contains(cell) || reseau == null)
				yield break;

			if (Amelioration)
			{
				if (mi.Event != MouseInputEvent.Down || !AmeliorationPossible(world, cell))
					yield break;

				foreach (var o in Finish(world, cell, cell, mi))
					yield return o;

				yield break;
			}

			if (mi.Event == MouseInputEvent.Down)
			{
				if (start == null)
				{
					start = cell;
					pressed = true;
					yield break;
				}

				foreach (var o in Finish(world, start.Value, cell, mi))
					yield return o;

				yield break;
			}

			if (mi.Event == MouseInputEvent.Up && pressed)
			{
				pressed = false;
				if (cell == start)
					yield break;

				foreach (var o in Finish(world, start.Value, cell, mi))
					yield return o;
			}
		}

		bool AmeliorationPossible(World world, CPos cell)
		{
			return reseau.PontRelie(cell, world.LocalPlayer).Any(t => t.PeutAmeliorer(Niveau));
		}

		IEnumerable<Order> Finish(World world, CPos a, CPos b, MouseInput mi)
		{
			var queued = mi.Modifiers.HasModifier(Modifiers.Shift);
			string ordre;
			uint extra = 0;
			switch (mode)
			{
				case ModeCPC.Pont:
					if (reseau.TraceePont(a, b, info.LongueurMax) == null)
					{
						// Tracé refusé : on recommence depuis le dernier clic.
						start = null;
						return Enumerable.Empty<Order>();
					}

					ordre = IngenieurCPC.OrdrePont;
					break;
				case ModeCPC.Beton:
					ordre = IngenieurCPC.OrdreBeton;
					break;
				default:
					ordre = IngenieurCPC.OrdreAmeliorer;
					extra = mode == ModeCPC.Ferroviaire ? 1u : 2u;
					break;
			}

			var orders = Ingenieurs(world)
				.Select(e => new Order(ordre, e, Target.FromCell(world, b), queued) { ExtraLocation = a, ExtraData = extra })
				.ToList();

			world.CancelInputMode();
			return orders;
		}

		void IOrderGenerator.Tick(World world)
		{
			if (!Ingenieurs(world).Any())
				world.CancelInputMode();
		}

		void IOrderGenerator.SelectionChanged(World world, IEnumerable<Actor> selected) { }

		IEnumerable<IRenderable> IOrderGenerator.Render(WorldRenderer wr, World world) { yield break; }

		IEnumerable<(CPos Cell, bool Valide)> Apercu(World world, CPos mouse)
		{
			if (reseau == null)
				yield break;

			switch (mode)
			{
				case ModeCPC.Pont:
				{
					if (start == null)
					{
						yield return (mouse, reseau.EstRive(mouse) || reseau.PeutPonter(mouse));
						yield break;
					}

					var trace = reseau.TraceePont(start.Value, mouse, info.LongueurMax);
					if (trace != null)
					{
						foreach (var c in trace)
							yield return (c, !world.ShroudObscures(c));
					}
					else if (start.Value != mouse)
					{
						foreach (var c in AguilaBridgePower.Line(start.Value, mouse))
							yield return (c, false);
					}
					else
						yield return (mouse, true);

					yield break;
				}

				case ModeCPC.Beton:
				{
					foreach (var c in IngenieurCPC.Rectangle(start ?? mouse, mouse, info.BetonMax))
						if (world.Map.Contains(c))
							yield return (c, reseau.PeutBetonner(c) && !world.ShroudObscures(c));

					yield break;
				}

				default:
				{
					var travees = reseau.PontRelie(mouse, world.LocalPlayer);
					if (travees.Count == 0)
					{
						yield return (mouse, false);
						yield break;
					}

					foreach (var t in travees)
						yield return (t.Self.Location, t.PeutAmeliorer(Niveau));

					yield break;
				}
			}
		}

		IEnumerable<IRenderable> IOrderGenerator.RenderAboveShroud(WorldRenderer wr, World world)
		{
			var mouse = wr.Viewport.ViewToWorld(Viewport.LastMousePos);
			var pal = wr.Palette(TileSet.TerrainPaletteInternalName);
			foreach (var (c, ok) in Apercu(world, mouse))
			{
				var t = ok ? valid : invalid;
				yield return new SpriteRenderable(t.Sprite, world.Map.CenterOfCell(c), WVec.Zero, -511, pal, 1f, t.Alpha,
					float3.Ones, TintModifiers.IgnoreWorldTint, true);
			}
		}

		IEnumerable<IRenderable> IOrderGenerator.RenderAnnotations(WorldRenderer wr, World world)
		{
			var font = Game.Renderer.Fonts["TinyBold"];
			var mouse = wr.Viewport.ViewToWorld(Viewport.LastMousePos);
			var pos = world.Map.CenterOfCell(mouse) + new WVec(0, 1024, 0);
			yield return new TextAnnotationRenderable(font, pos, 0, info.TextColor, Noms[(int)mode]);
			yield return new TextAnnotationRenderable(font, pos + new WVec(0, 384, 0), 0, info.TextColor,
				$"{Cout()} — touche de déploiement : mode suivant");
		}

		string Cout()
		{
			return mode switch
			{
				ModeCPC.Pont => $"${info.CoutTravee} par travée, {info.LongueurMax} au plus",
				ModeCPC.Beton => $"${info.CoutBeton} par case, {info.BetonMax}×{info.BetonMax} au plus",
				ModeCPC.Ferroviaire => $"${info.CoutFerroviaire} par travée",
				_ => $"${info.CoutFortifie} par travée",
			};
		}

		string IOrderGenerator.GetCursor(World world, CPos cell, int2 worldPixel, MouseInput mi)
		{
			if (!world.Map.Contains(cell) || reseau == null)
				return info.BlockedCursor;

			if (Amelioration)
				return AmeliorationPossible(world, cell) ? info.Cursor : info.BlockedCursor;

			return info.Cursor;
		}

		bool IOrderGenerator.HandleKeyPress(KeyInput e) { return false; }

		void IOrderGenerator.Deactivate() { }
	}
}
