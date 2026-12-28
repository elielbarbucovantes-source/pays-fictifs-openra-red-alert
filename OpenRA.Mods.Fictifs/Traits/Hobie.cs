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
using OpenRA.Activities;
using OpenRA.Mods.Common.Effects;
using OpenRA.Mods.Common.Orders;
using OpenRA.Mods.Common.Pathfinder;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Fictifs.Activities;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	[Desc("Hobie : se déploie pour poser un gâteau sur sa case. Un seul gâteau à la fois ;",
		"le suivant est prêt ChargeDelay ticks après la disparition (fini ou détruit) du précédent.",
		"Les IA le posent quand des ennemis approchent.")]
	public class PatissiereHobieInfo : ConditionalTraitInfo
	{
		[ActorReference]
		[FieldLoader.Require]
		[Desc("Acteur du gâteau (doit avoir GateauHobie).")]
		public readonly string Actor = null;

		[Desc("Ticks pour préparer un gâteau (après la fin du précédent).")]
		public readonly int ChargeDelay = 3000;

		[Desc("Le premier gâteau est prêt dès la sortie de la caserne.")]
		public readonly bool StartCharged = false;

		[Desc("Texte pour le propriétaire quand un gâteau est prêt.")]
		public readonly string ReadyTextNotification = null;

		[Desc("IA : nombre minimal d'unités ennemies dans le rayon d'attraction pour poser le gâteau.")]
		public readonly int BotMinEnemies = 3;

		[VoiceReference]
		public readonly string Voice = "Action";

		public readonly string DeployCursor = "deploy";
		public readonly string DeployBlockedCursor = "deploy-blocked";

		public readonly Color ChargeColor = Color.HotPink;

		public override object Create(ActorInitializer init) { return new PatissiereHobie(this); }
	}

	public class PatissiereHobie : ConditionalTrait<PatissiereHobieInfo>, ITick, IIssueOrder, IResolveOrder,
		IOrderVoice, IIssueDeployOrder, ISelectionBar, ISync
	{
		const string OrderID = "PoserGateau";

		[Sync]
		int charge;

		Actor gateau;

		public PatissiereHobie(PatissiereHobieInfo info)
			: base(info)
		{
			charge = info.StartCharged ? info.ChargeDelay : 0;
		}

		bool GateauEnPlace => gateau != null && !gateau.IsDead && gateau.IsInWorld;

		bool Pret => !IsTraitDisabled && charge >= Info.ChargeDelay && !GateauEnPlace;

		void ITick.Tick(Actor self)
		{
			if (IsTraitDisabled)
				return;

			if (gateau != null && !GateauEnPlace)
				gateau = null;

			if (gateau == null && charge < Info.ChargeDelay && ++charge == Info.ChargeDelay)
				TextNotificationsManager.AddTransientLine(Info.ReadyTextNotification, self.Owner);

			// IA : le gâteau est posé quand des ennemis approchent (et qu'ils sont plus nombreux que nos unités).
			if (self.Owner.IsBot && Pret && (self.World.WorldTick + self.ActorID) % 25 == 0 && self.IsInWorld)
			{
				var gi = self.World.Map.Rules.Actors[Info.Actor].TraitInfo<GateauHobieInfo>();
				int ennemis = 0, amis = 0;
				foreach (var a in self.World.FindActorsInCircle(self.CenterPosition, gi.AttractionRange))
				{
					if (!GateauHobie.Attirable(a, self.Location))
						continue;

					if (a.Owner.RelationshipWith(self.Owner) == PlayerRelationship.Enemy)
						ennemis++;
					else
						amis++;
				}

				if (ennemis >= Info.BotMinEnemies && ennemis > amis)
					Poser(self);
			}
		}

		void Poser(Actor self)
		{
			charge = 0;
			SuiviSucces.Signaler(self.Owner, "gateaux");
			var cell = self.Location;
			var owner = self.Owner;
			self.World.AddFrameEndTask(w =>
			{
				gateau = w.CreateActor(Info.Actor, new TypeDictionary
				{
					new LocationInit(cell),
					new OwnerInit(owner),
				});
			});
		}

		IEnumerable<IOrderTargeter> IIssueOrder.Orders
		{
			get
			{
				if (!IsTraitDisabled)
					yield return new DeployOrderTargeter(OrderID, 5, () => Pret ? Info.DeployCursor : Info.DeployBlockedCursor);
			}
		}

		Order IIssueOrder.IssueOrder(Actor self, IOrderTargeter order, in Target target, bool queued)
		{
			return order.OrderID == OrderID ? new Order(OrderID, self, queued) : null;
		}

		Order IIssueDeployOrder.IssueDeployOrder(Actor self, bool queued) { return new Order(OrderID, self, queued); }

		bool IIssueDeployOrder.CanIssueDeployOrder(Actor self, bool queued) { return Pret; }

		string IOrderVoice.VoicePhraseForOrder(Actor self, Order order)
		{
			return order.OrderString == OrderID && Pret ? Info.Voice : null;
		}

		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString == OrderID && Pret && self.IsInWorld)
				Poser(self);
		}

		float ISelectionBar.GetValue()
		{
			if (IsTraitDisabled || GateauEnPlace)
				return 0;

			return (float)charge / Info.ChargeDelay;
		}

		Color ISelectionBar.GetColor() { return Info.ChargeColor; }

		bool ISelectionBar.DisplayWhenEmpty => false;
	}

	[Desc("Gâteau de Hobie : toutes les unités terrestres dans le rayon (de tous les joueurs) y sont attirées,",
		"irrésistiblement, et le mangent. Chaque mangeur coûte DrainPerSecond $ par seconde à son propriétaire,",
		"versés au propriétaire du gâteau. Le gâteau disparaît quand ses bouchées sont mangées, ou détruit.",
		"Les mangeurs ne peuvent pas l'abîmer.")]
	public class GateauHobieInfo : TraitInfo
	{
		[Desc("Rayon d'attraction.")]
		public readonly WDist AttractionRange = WDist.FromCells(10);

		[Desc("Distance à laquelle une unité mange.")]
		public readonly WDist EatRange = new(2560);

		[Desc("Distance à laquelle une unité arrêtée (bloquée par la foule) mange quand même.")]
		public readonly WDist StuckEatRange = WDist.FromCells(5);

		[Desc("Une unité emportée plus loin que ça (téléportée…) est libérée.")]
		public readonly WDist EscapeRange = WDist.FromCells(16);

		[Desc("Bouchées : une par mangeur et par seconde.")]
		public readonly int Bites = 300;

		[Desc("$ prélevés par mangeur et par seconde.")]
		public readonly int DrainPerSecond = 3;

		[Desc("Ticks par seconde de jeu.")]
		public readonly int TicksPerSecond = 25;

		[Desc("Ticks entre deux recherches d'unités à attirer.")]
		public readonly int ScanInterval = 10;

		[GrantedConditionReference]
		[Desc("Conditions accordées selon ce qui reste (moins de 75 %, 50 %, 25 %).")]
		public readonly string[] EatenConditions = { "gateau-entame", "gateau-moitie", "gateau-fin" };

		[Desc("Texte affiché à tous les joueurs quand le gâteau est posé.")]
		public readonly string PlacedTextNotification = null;

		[Desc("Montrer les gains au-dessus du gâteau (toutes les ShowTicksInterval ticks).")]
		public readonly bool ShowTicks = true;

		public readonly int ShowTicksInterval = 125;

		public readonly Color BitesColor = Color.Gold;

		public override object Create(ActorInitializer init) { return new GateauHobie(this); }
	}

	public class GateauHobie : ITick, INotifyAddedToWorld, IDamageModifier, ISelectionBar, ISync
	{
		readonly GateauHobieInfo info;
		readonly Dictionary<Actor, (MangerGateau Activite, int Depuis)> mangeurs = new();

		[Sync]
		int bouchees;

		int gains;
		int etape;
		int jeton = Actor.InvalidConditionToken;
		bool fini;

		public GateauHobie(GateauHobieInfo info)
		{
			this.info = info;
			bouchees = info.Bites;
		}

		/// <summary>Unité terrestre de joueur, mobile, capable d'aller sur la case du gâteau (Hobie exceptée).</summary>
		public static bool Attirable(Actor a, CPos case_)
		{
			if (a.IsDead || !a.IsInWorld || a.Owner.NonCombatant
				|| a.Info.HasTraitInfo<PatissiereHobieInfo>() || a.Info.HasTraitInfo<AircraftInfo>())
				return false;

			var mobile = a.TraitOrDefault<Mobile>();
			return mobile != null && !mobile.IsTraitDisabled && !mobile.IsTraitPaused
				&& mobile.Locomotor.MovementCostForCell(case_) != PathGraph.MovementCostForUnreachableCell;
		}

		void INotifyAddedToWorld.AddedToWorld(Actor self)
		{
			TextNotificationsManager.AddTransientLine(info.PlacedTextNotification, null);
		}

		void ITick.Tick(Actor self)
		{
			if (fini || !self.IsInWorld)
				return;

			var tick = self.World.WorldTick;
			if (tick % info.ScanInterval == 0)
				Attirer(self, tick);

			if (tick % info.TicksPerSecond == 0)
				Manger(self);

			if (info.ShowTicks && gains > 0 && tick % info.ShowTicksInterval == 0)
			{
				if (self.Owner.IsAlliedWith(self.World.RenderPlayer))
				{
					var montant = gains;
					self.World.AddFrameEndTask(w => w.Add(new FloatingText(self.CenterPosition, self.Owner.Color,
						FloatingText.FormatCashTick(montant), 30)));
				}

				gains = 0;
			}
		}

		void Attirer(Actor self, int tick)
		{
			foreach (var a in self.World.FindActorsInCircle(self.CenterPosition, info.AttractionRange))
			{
				if (!Attirable(a, self.Location))
					continue;

				// Déjà en route vers ce gâteau (ou un autre) ?
				if (a.CurrentActivity is MangerGateau)
					continue;

				if (mangeurs.TryGetValue(a, out var m) && m.Activite.State != ActivityState.Done
					&& (m.Activite.State != ActivityState.Queued || tick - m.Depuis < 50))
					continue;

				// Une activité ininterruptible (parachute, transformation…) se termine d'abord.
				if (a.CurrentActivity != null && !a.CurrentActivity.IsInterruptible)
					continue;

				var activite = new MangerGateau(a, self, info.EatRange, info.StuckEatRange, info.EscapeRange);
				a.QueueActivity(false, activite);
				mangeurs[a] = (activite, tick);
			}
		}

		void Manger(Actor self)
		{
			var proprio = self.Owner.PlayerActor.Trait<PlayerResources>();
			var partis = new List<Actor>();
			var n = 0;
			var gourmands = 0;
			foreach (var kv in mangeurs)
			{
				var a = kv.Key;
				var act = kv.Value.Activite;
				if (a.IsDead || !a.IsInWorld || act.State == ActivityState.Done)
				{
					partis.Add(a);
					continue;
				}

				if (act.State != ActivityState.Active || !act.Mange)
					continue;

				n++;
				if (a.Owner == self.Owner)
				{
					gourmands++;
					continue;
				}

				var pris = -a.Owner.PlayerActor.Trait<PlayerResources>().ChangeCash(-info.DrainPerSecond);
				if (pris > 0)
				{
					proprio.GiveCash(pris);
					gains += pris;
					SuiviSucces.Signaler(self.Owner, "gateau.gains", pris);
					SuiviSucces.Signaler(a.Owner, "gateau.note", pris);
				}
			}

			foreach (var a in partis)
				mangeurs.Remove(a);

			SuiviSucces.SignalerMaximum(self.Owner, "gateau.convives.max", n);
			SuiviSucces.SignalerMaximum(self.Owner, "gateau.gourmands.max", gourmands);

			if (n == 0)
				return;

			bouchees -= n;
			if (bouchees <= 0)
			{
				// Fini : il disparaît, les mangeurs sont libérés (leur activité voit le gâteau disparaître).
				fini = true;
				self.World.AddFrameEndTask(w => self.Dispose());
				return;
			}

			var reste = bouchees * 100 / info.Bites;
			var nouvelle = reste > 75 ? 0 : reste > 50 ? 1 : reste > 25 ? 2 : 3;
			if (nouvelle != etape)
			{
				etape = nouvelle;
				if (jeton != Actor.InvalidConditionToken)
					jeton = self.RevokeCondition(jeton);

				if (etape > 0 && etape <= info.EatenConditions.Length)
					jeton = self.GrantCondition(info.EatenConditions[etape - 1]);
			}
		}

		int IDamageModifier.GetDamageModifier(Actor attacker, Damage damage)
		{
			// Ceux qui mangent le gâteau ne peuvent pas l'abîmer.
			return attacker != null && attacker.CurrentActivity is MangerGateau && mangeurs.ContainsKey(attacker) ? 0 : 100;
		}

		float ISelectionBar.GetValue() { return (float)bouchees / info.Bites; }

		Color ISelectionBar.GetColor() { return info.BitesColor; }

		bool ISelectionBar.DisplayWhenEmpty => false;
	}
}
