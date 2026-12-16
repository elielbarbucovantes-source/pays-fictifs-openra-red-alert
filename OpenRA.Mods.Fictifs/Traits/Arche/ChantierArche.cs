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
using OpenRA.Mods.Common;
using OpenRA.Mods.Common.Graphics;
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Semelle céleste (Fétichistan) : la cale de construction assemble la Semelle tant que des
	// ateliers de soutien, construits autour par le joueur ou par ses alliés, la financent.
	// Chaque atelier actif (alimenté, terminé) prélève sa part sur l'argent de SON propriétaire
	// et fait avancer la construction d'autant : plus il y a d'ateliers, plus ça va vite.
	// Cale détruite : tout est perdu. Une seule Semelle à la fois par joueur.
	public enum EtatChantierArche { Inactif, EnService, SansAtelier, Construction }

	[Desc("Builds the flying " + nameof(ChantierArche) + " actor, paid and sped up by nearby allied workshops (" +
		nameof(AtelierArche) + ").")]
	public class ChantierArcheInfo : ConditionalTraitInfo
	{
		[ActorReference]
		[FieldLoader.Require]
		[Desc("Actor created when the construction is complete.")]
		public readonly string Arche = null;

		[ActorReference]
		[Desc("While the owner has one of these actors, nothing is built (one Arche at a time).")]
		public readonly HashSet<string> ArcheTypes = new();

		[Desc("Total cost of the Arche, paid by the workshops.")]
		public readonly int Total = 30000;

		[Desc("Ticks between two payments.")]
		public readonly int Interval = 25;

		[Desc("Paid by each active workshop at every payment (and added to the progress).")]
		public readonly int ParAtelier = 20;

		[Desc("Workshops beyond this number do not speed up the construction.")]
		public readonly int MaxAteliers = 6;

		[Desc("Workshops must be within this range of the berth.")]
		public readonly WDist Portee = WDist.FromCells(13);

		[GrantedConditionReference]
		[Desc("Condition granted once per completed quarter of the construction (stacked: arche-progres >= 2...).")]
		public readonly string ProgressCondition = null;

		[Desc("Number of stages of " + nameof(ProgressCondition) + ".")]
		public readonly int ProgressSteps = 4;

		[Desc("The Arche appears above this cell offset, at this altitude.")]
		public readonly CVec SpawnOffset = CVec.Zero;

		public readonly WDist SpawnAltitude = new(2048);

		public readonly WAngle SpawnFacing = new(384);

		[NotificationReference("Speech")]
		public readonly string CompleteNotification = null;

		public readonly string CompleteTextNotification = null;

		[Desc("Shown to the allies of the owner when the berth is complete.")]
		public readonly string AllyTextNotification = null;

		[Desc("Name shown above the berth.")]
		public readonly string Nom = "Semelle céleste";

		public readonly Color BarColor = Color.FromArgb(230, 190, 60);

		public override object Create(ActorInitializer init) { return new ChantierArche(init.Self, this); }
	}

	public class ChantierArche : ConditionalTrait<ChantierArcheInfo>, ITick, ISelectionBar,
		IRenderAnnotationsWhenSelected
	{
		readonly Actor self;
		readonly Stack<int> progressTokens = new();

		[Sync]
		int progress;

		int ticks;
		bool annonce;

		public int Progress => progress;
		public int ActiveAteliers { get; private set; }
		public int AteliersProches { get; private set; }
		public EtatChantierArche Etat { get; private set; }

		public ChantierArche(Actor self, ChantierArcheInfo info)
			: base(info)
		{
			this.self = self;
		}

		public static bool EstAtelierDe(Actor atelier, Actor cale, WDist portee)
		{
			return atelier.IsInWorld && !atelier.IsDead && !cale.IsDead
				&& atelier.Owner.IsAlliedWith(cale.Owner)
				&& (atelier.CenterPosition - cale.CenterPosition).HorizontalLengthSquared <= portee.LengthSquared;
		}

		bool ArcheEnService()
		{
			return self.World.Actors.Any(a => a.Owner == self.Owner && !a.IsDead && Info.ArcheTypes.Contains(a.Info.Name));
		}

		// RequiresCondition: !build-incomplete : la cale est terminée.
		protected override void TraitEnabled(Actor self)
		{
			if (annonce || string.IsNullOrEmpty(Info.AllyTextNotification))
				return;

			annonce = true;
			foreach (var p in self.World.Players)
				if (p != self.Owner && !p.NonCombatant && p.IsAlliedWith(self.Owner))
					TextNotificationsManager.AddTransientLine(Info.AllyTextNotification.Replace("{joueur}", self.Owner.PlayerName), p);
		}

		void ITick.Tick(Actor self)
		{
			if (IsTraitDisabled)
			{
				Etat = EtatChantierArche.Inactif;
				return;
			}

			if (++ticks % Info.Interval != 0)
				return;

			if (ArcheEnService())
			{
				Etat = EtatChantierArche.EnService;
				ActiveAteliers = 0;
				return;
			}

			var ateliers = self.World.ActorsWithTrait<AtelierArche>()
				.Where(p => EstAtelierDe(p.Actor, self, Info.Portee))
				.ToList();

			AteliersProches = ateliers.Count;
			var actifs = 0;
			foreach (var p in ateliers)
			{
				if (actifs >= Info.MaxAteliers || progress >= Info.Total)
					break;

				if (!p.Trait.Actif)
					continue;

				var part = Math.Min(Info.ParAtelier, Info.Total - progress);
				var resources = p.Actor.Owner.PlayerActor.Trait<PlayerResources>();
				if (!resources.TakeCash(part, true))
					continue;

				progress += part;
				actifs++;
			}

			ActiveAteliers = actifs;
			Etat = actifs > 0 ? EtatChantierArche.Construction : EtatChantierArche.SansAtelier;
			UpdateProgressCondition();

			if (progress >= Info.Total)
				Terminer();
		}

		void UpdateProgressCondition()
		{
			if (string.IsNullOrEmpty(Info.ProgressCondition))
				return;

			var wanted = (int)((long)progress * Info.ProgressSteps / Info.Total);
			while (progressTokens.Count < wanted)
				progressTokens.Push(self.GrantCondition(Info.ProgressCondition));

			while (progressTokens.Count > wanted)
				self.RevokeCondition(progressTokens.Pop());
		}

		void Terminer()
		{
			progress = 0;
			UpdateProgressCondition();
			Etat = EtatChantierArche.EnService;

			var cell = self.Location + Info.SpawnOffset;
			var owner = self.Owner;
			var position = self.World.Map.CenterOfCell(cell) + new WVec(0, 0, Info.SpawnAltitude.Length);
			self.World.AddFrameEndTask(w =>
			{
				w.CreateActor(Info.Arche, new TypeDictionary
				{
					new LocationInit(cell),
					new CenterPositionInit(position),
					new OwnerInit(owner),
					new FacingInit(Info.SpawnFacing),
				});
			});

			Game.Sound.PlayNotification(self.World.Map.Rules, owner, "Speech", Info.CompleteNotification, owner.Faction.InternalName);
			if (!string.IsNullOrEmpty(Info.CompleteTextNotification))
				TextNotificationsManager.AddTransientLine(Info.CompleteTextNotification, owner);
		}

		public string Statut()
		{
			var pct = (int)(progress * 100L / Info.Total);
			return Etat switch
			{
				EtatChantierArche.EnService => $"{Info.Nom} en service",
				EtatChantierArche.SansAtelier when AteliersProches == 0 => $"{Info.Nom} {pct} % — aucun atelier",
				EtatChantierArche.SansAtelier => $"{Info.Nom} {pct} % — à l'arrêt (courant ou argent)",
				EtatChantierArche.Construction => $"{Info.Nom} {pct} % — {ActiveAteliers} atelier{(ActiveAteliers > 1 ? "s" : "")}",
				_ => $"{Info.Nom} {pct} %",
			};
		}

		float ISelectionBar.GetValue()
		{
			return IsTraitDisabled || Etat == EtatChantierArche.EnService ? 0 : (float)progress / Info.Total;
		}

		Color ISelectionBar.GetColor() { return Info.BarColor; }

		bool ISelectionBar.DisplayWhenEmpty => false;

		IEnumerable<IRenderable> IRenderAnnotationsWhenSelected.RenderAnnotations(Actor self, WorldRenderer wr)
		{
			if (IsTraitDisabled || self.World.FogObscures(self))
				yield break;

			var font = Game.Renderer.Fonts["Bold"];
			var pos = self.CenterPosition + new WVec(0, -1536, 0);
			yield return new TextAnnotationRenderable(font, pos, 0, Info.BarColor, Statut());
		}

		bool IRenderAnnotationsWhenSelected.SpatiallyPartitionable => true;
	}

	[Desc("Support workshop of a " + nameof(ChantierArche) + ": finances it with its owner's money while active.")]
	public class AtelierArcheInfo : PausableConditionalTraitInfo
	{
		public override object Create(ActorInitializer init) { return new AtelierArche(this); }
	}

	public class AtelierArche : PausableConditionalTrait<AtelierArcheInfo>
	{
		public AtelierArche(AtelierArcheInfo info)
			: base(info) { }

		public bool Actif => !IsTraitDisabled && !IsTraitPaused;
	}

	[Desc("Building that can only be placed near an allied (or own) " + nameof(ChantierArche) + ".")]
	public class AtelierArcheBuildingInfo : BuildingInfo
	{
		[Desc("Distance to the berth's center (the workshop's center must be closer).")]
		public readonly WDist PorteeChantier = WDist.FromCells(12);

		[Desc("Workshops must be at least this far from each other (center to center), whoever owns them.")]
		public readonly WDist EspacementMin = WDist.FromCells(5);

		public override bool IsCloseEnoughToBase(World world, Player p, ActorInfo ai, CPos topLeft)
		{
			if (p.PlayerActor.Trait<DeveloperMode>().BuildAnywhere)
				return true;

			var center = world.Map.CenterOfCell(topLeft) + CenterOffset(world);
			var portee = PorteeChantier.LengthSquared;
			var espacement = EspacementMin.LengthSquared;
			if (world.ActorsWithTrait<AtelierArche>().Any(a => a.Actor.IsInWorld && !a.Actor.IsDead
				&& (a.Actor.CenterPosition - center).HorizontalLengthSquared < espacement))
				return false;

			return world.ActorsWithTrait<ChantierArche>().Any(c => !c.Trait.IsTraitDisabled
				&& c.Actor.IsInWorld && !c.Actor.IsDead && c.Actor.Owner.IsAlliedWith(p)
				&& (c.Actor.CenterPosition - center).HorizontalLengthSquared <= portee);
		}
	}

	[TraitLocation(SystemActors.Player)]
	[Desc("Gives a prerequisite while an allied (or own) " + nameof(ChantierArche) + " stands (to build its workshops).")]
	public class PrerequisiteChantierAllieInfo : TraitInfo, ITechTreePrerequisiteInfo
	{
		[FieldLoader.Require]
		public readonly string Prerequisite = null;

		public readonly int Interval = 25;

		IEnumerable<string> ITechTreePrerequisiteInfo.Prerequisites(ActorInfo info) { yield return Prerequisite; }

		public override object Create(ActorInitializer init) { return new PrerequisiteChantierAllie(this); }
	}

	public class PrerequisiteChantierAllie : ITechTreePrerequisite, ITick
	{
		readonly PrerequisiteChantierAllieInfo info;
		bool actif;

		public PrerequisiteChantierAllie(PrerequisiteChantierAllieInfo info) { this.info = info; }

		IEnumerable<string> ITechTreePrerequisite.ProvidesPrerequisites
		{
			get
			{
				if (actif)
					yield return info.Prerequisite;
			}
		}

		void ITick.Tick(Actor self)
		{
			if (self.World.WorldTick % info.Interval != 0)
				return;

			var owner = self.Owner;
			var now = self.World.ActorsWithTrait<ChantierArche>().Any(c => !c.Trait.IsTraitDisabled
				&& c.Actor.IsInWorld && !c.Actor.IsDead && c.Actor.Owner.IsAlliedWith(owner));

			if (now == actif)
				return;

			actif = now;
			self.TraitOrDefault<TechTree>()?.Update();
		}
	}
}
