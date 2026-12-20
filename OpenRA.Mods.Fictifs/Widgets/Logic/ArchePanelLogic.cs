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
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Widgets;
using OpenRA.Mods.Fictifs.Orders;
using OpenRA.Mods.Fictifs.Traits;
using OpenRA.Traits;
using OpenRA.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets.Logic
{
	// Panneau de la Semelle céleste (Fétichistan), en bas à gauche quand une Semelle à soi est
	// sélectionnée : contenu de la soute et du pont, les 4 canons railgun (état, cible,
	// « Viser » pour désigner une cible lointaine, « Auto » pour rendre la main), et les
	// commandes : parachutage, décollage des avions, débarquement, poser / décoller.
	public class ArchePanelLogic : ChromeLogic
	{
		readonly World world;
		Actor arche;
		int selectionHash = -1;

		[ObjectCreator.UseCtor]
		public ArchePanelLogic(Widget widget, World world)
		{
			this.world = world;
			widget.IsVisible = () => Arche() != null;

			widget.Get<LabelWidget>("TITRE").GetText = () => Arche() is Actor a ? Nom(a) : "";
			widget.Get<LabelWidget>("SOUTE").GetText = () => Arche() is Actor a ? Capacites(a) : "";
			widget.Get<LabelWidget>("CONTENU").GetText = () => Arche() is Actor a ? Contenu(a) : "";

			for (var i = 0; i < 4; i++)
			{
				var index = (uint)i;
				widget.Get<LabelWidget>("ETAT" + (i + 1)).GetText = () => EtatCanon(index);

				var viser = widget.Get<ButtonWidget>("VISER" + (i + 1));
				viser.IsDisabled = () => Canon(index) == null;
				viser.IsHighlighted = () => Ciblage(index);
				viser.OnClick = () => Viser(index);

				var auto = widget.Get<ButtonWidget>("AUTO" + (i + 1));
				auto.IsDisabled = () => !(Canon(index)?.ADesignee ?? false);
				auto.OnClick = () => Ordre(CanonsArche.OrderAuto, index);
			}

			var tous = widget.Get<ButtonWidget>("VISER_TOUS");
			tous.IsDisabled = () => Canons() == null;
			tous.IsHighlighted = () => Ciblage(CanonsArche.Tous);
			tous.OnClick = () => Viser(CanonsArche.Tous);

			var autoTous = widget.Get<ButtonWidget>("AUTO_TOUS");
			autoTous.IsDisabled = () => !(Canons()?.Canons.Any(c => c.ADesignee) ?? false);
			autoTous.OnClick = () => Ordre(CanonsArche.OrderAuto, CanonsArche.Tous);

			var para = widget.Get<ButtonWidget>("PARACHUTAGE");
			para.IsDisabled = () => !(Arche()?.TraitOrDefault<ParaDropOnOrder>()?.CanDrop ?? false);
			para.IsHighlighted = () => world.OrderGenerator is ParaDropTargeting;
			para.OnClick = () =>
			{
				if (world.OrderGenerator is ParaDropTargeting)
				{
					world.CancelInputMode();
					return;
				}

				var drop = Arche()?.TraitOrDefault<ParaDropOnOrder>();
				if (drop != null && drop.CanDrop)
					world.OrderGenerator = new ParaDropTargeting(world, drop.Info, true);
			};

			var avions = widget.Get<ButtonWidget>("AVIONS");
			avions.IsDisabled = () => !(Arche()?.TraitOrDefault<AircraftCarrier>()?.HasReadyAircraft ?? false);
			avions.OnClick = () => Ordre(AircraftCarrier.LaunchOnlyOrder, 0);

			var debarquer = widget.Get<ButtonWidget>("DEBARQUER");
			debarquer.IsDisabled = () =>
			{
				var cargo = Arche()?.TraitOrDefault<Cargo>();
				return cargo == null || cargo.IsEmpty() || !cargo.CanUnload();
			};
			debarquer.OnClick = () => Ordre("Unload", 0);

			for (var i = 0; i < 2; i++)
			{
				var index = i;
				var module = widget.Get<ButtonWidget>("MODULE" + (i + 1));
				module.GetText = () => TexteModule(index);
				module.IsDisabled = () => !(Modules() is ModulesSemelle m && index < m.Etat.Length && m.PeutAcheter(index));
				module.OnClick = () => Ordre(ModulesSemelle.OrderAcheter, (uint)index);
			}

			var poser = widget.Get<ButtonWidget>("POSER");
			poser.GetText = () => Arche()?.Info.HasTraitInfo<AircraftInfo>() ?? true ? "Poser (F)" : "Décoller (F)";
			poser.OnClick = () => Ordre("DeployTransform", 0);
		}

		Actor Arche()
		{
			if (world.LocalPlayer == null)
				return null;

			if (selectionHash != world.Selection.Hash || (arche != null && (arche.IsDead || !arche.IsInWorld)))
			{
				selectionHash = world.Selection.Hash;
				arche = world.Selection.Actors.FirstOrDefault(a => a.Owner == world.LocalPlayer && a.IsInWorld && !a.IsDead
					&& a.Info.HasTraitInfo<CanonsArcheInfo>());
			}

			return arche != null && !arche.IsDead && arche.IsInWorld ? arche : null;
		}

		ModulesSemelle Modules() { return Arche()?.TraitOrDefault<ModulesSemelle>(); }

		string TexteModule(int i)
		{
			var m = Modules();
			if (m == null || i >= m.Etat.Length)
				return "";

			var nom = m.Info.Names[i];
			if (m.Installe(i))
				return nom + " : installé";

			if (m.EnCours(i))
				return m.Info.CanInstall
					? $"{nom} : {m.Etat[i] * 100 / m.Info.InstallTimes[i]} %"
					: $"{nom} : posez-la ({m.Etat[i] * 100 / m.Info.InstallTimes[i]} %)";

			return m.Info.CanInstall ? $"{nom} ({m.Info.Costs[i]} $)" : $"{nom} : à la pose";
		}

		CanonsArche Canons() { return Arche()?.TraitOrDefault<CanonsArche>(); }

		CanonsArche.Canon Canon(uint i)
		{
			var c = Canons();
			return c != null && i < c.Canons.Count ? c.Canons[(int)i] : null;
		}

		bool Ciblage(uint index)
		{
			return world.OrderGenerator is CanonArcheTargeting t && t.Arche == Arche() && t.Canon == index;
		}

		void Viser(uint index)
		{
			if (Ciblage(index))
			{
				world.CancelInputMode();
				return;
			}

			var a = Arche();
			var c = Canons();
			if (a != null && c != null)
				world.OrderGenerator = new CanonArcheTargeting(a, c, index);
		}

		void Ordre(string order, uint extra)
		{
			var a = Arche();
			if (a != null)
				world.IssueOrder(new Order(order, a, false) { ExtraData = extra });
		}

		static string Nom(Actor a)
		{
			var tooltip = a.TraitsImplementing<Tooltip>().FirstOrDefault(t => !t.IsTraitDisabled);
			var etat = a.Info.HasTraitInfo<AircraftInfo>() ? "en vol" : "posée";
			return $"{tooltip?.Info.Name ?? a.Info.Name} ({etat})";
		}

		static string NomDe(Actor a)
		{
			var tooltip = a.TraitsImplementing<Tooltip>().FirstOrDefault(t => !t.IsTraitDisabled);
			return tooltip?.Info.Name ?? a.Info.Name;
		}

		static string Capacites(Actor a)
		{
			var cargo = a.TraitOrDefault<Cargo>();
			var carrier = a.TraitOrDefault<AircraftCarrier>();
			var parts = new List<string>();
			if (cargo != null)
				parts.Add($"Soute : {cargo.Passengers.Count()} / {cargo.Info.MaxWeight}");

			if (carrier != null)
				parts.Add($"Pont : {carrier.Count} / {carrier.MaxAircraft} avions ({carrier.Readiness.Count(r => r)} prêts)");

			return string.Join("     ", parts);
		}

		static string Contenu(Actor a)
		{
			var noms = new List<Actor>();
			var cargo = a.TraitOrDefault<Cargo>();
			if (cargo != null)
				noms.AddRange(cargo.Passengers);

			var carrier = a.TraitOrDefault<AircraftCarrier>();
			if (carrier != null)
				noms.AddRange(carrier.StowedActors);

			if (noms.Count == 0)
				return "Vide : faites entrer des unités quand la Semelle est posée,\nposez-y des avions (clic droit sur la Semelle).";

			var groupes = noms.GroupBy(NomDe).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
				.Select(g => $"{g.Count()} {g.Key}").ToList();

			// Le libellé passe à la ligne tout seul (WordWrap).
			return string.Join(" · ", groupes);
		}

		string EtatCanon(uint index)
		{
			var c = Canon(index);
			if (c == null)
				return "";

			var arm = c.Armament;
			var recharge = arm.FireDelay > 0
				? $"recharge {System.Math.Clamp(100 - arm.FireDelay * 100 / System.Math.Max(1, arm.Weapon.ReloadDelay), 0, 100)} %"
				: "prêt";

			string mode;
			if (c.ADesignee)
				mode = c.Designee.Type == TargetType.Actor ? "→ " + NomDe(c.Designee.Actor) : "→ point au sol";
			else if (c.Auto.Type == TargetType.Actor)
				mode = "auto → " + NomDe(c.Auto.Actor);
			else
				mode = "auto";

			return $"Canon {index + 1} : {recharge}, {mode}";
		}
	}
}
