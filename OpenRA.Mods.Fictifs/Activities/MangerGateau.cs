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

using System.Linq;
using OpenRA.Activities;
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Activities
{
	/// <summary>
	/// Unité attirée par un gâteau de Hobie : elle y court et le mange jusqu'à ce qu'il soit fini ou
	/// détruit. Ininterruptible : les ordres du joueur sont ignorés (et retirés de la file) tant que
	/// le gâteau existe. Ensuite l'unité redevient libre, à l'arrêt.
	/// </summary>
	public class MangerGateau : Activity
	{
		public readonly Actor Gateau;
		readonly IMove move;
		readonly WDist porteeRepas;
		readonly WDist porteeBloquee;
		readonly WDist porteeFuite;
		readonly AutoTarget autoTarget;
		readonly AttackFollow[] attaques;
		UnitStance attitude;
		int attente;

		/// <summary>Vrai quand l'unité est assez près pour manger (le gâteau compte alors ses bouchées).</summary>
		public bool Mange { get; private set; }

		public MangerGateau(Actor self, Actor gateau, WDist porteeRepas, WDist porteeBloquee, WDist porteeFuite)
		{
			Gateau = gateau;
			move = self.Trait<IMove>();
			this.porteeRepas = porteeRepas;
			this.porteeBloquee = porteeBloquee;
			this.porteeFuite = porteeFuite;
			autoTarget = self.TraitOrDefault<AutoTarget>();
			attaques = self.TraitsImplementing<AttackFollow>().ToArray();
			IsInterruptible = false;
			ChildHasPriority = false;
		}

		// Pendant le repas, l'unité ne tire plus (attitude « cessez-le-feu ») ; on rend ensuite
		// l'attitude d'origine, ou la dernière choisie par le joueur pendant le repas.
		void CessezLeFeu(Actor self)
		{
			if (autoTarget == null || autoTarget.Stance == UnitStance.HoldFire)
				return;

			attitude = autoTarget.Stance;
			autoTarget.SetStance(self, UnitStance.HoldFire);
			foreach (var a in attaques)
				a.ClearRequestedTarget();
		}

		bool GateauDisparu => Gateau.IsDead || !Gateau.IsInWorld;

		public override bool Tick(Actor self)
		{
			// Les ordres donnés entretemps (déplacement, attaque, arrêt…) sont jetés : irrésistible.
			Cancel(self);
			CessezLeFeu(self);

			var distance = (Gateau.CenterPosition - self.CenterPosition).HorizontalLength;
			if (GateauDisparu || distance > porteeFuite.Length)
			{
				Mange = false;
				if (ChildActivity == null)
					return true;

				ChildActivity.Cancel(self);
				TickChild(self);
				return false;
			}

			if (ChildActivity != null)
			{
				// En route : on mange dès qu'on est à portée, même si le déplacement n'est pas fini.
				Mange = distance <= porteeRepas.Length;
				TickChild(self);
				return false;
			}

			// Arrivé (ou bloqué par la foule) : on mange si on est assez près, sinon on réessaie.
			Mange = distance <= porteeBloquee.Length;
			if (!Mange && --attente <= 0)
			{
				attente = 50;
				QueueChild(move.MoveWithinRange(Target.FromActor(Gateau), porteeRepas, targetLineColor: Color.Pink));
			}

			return false;
		}

		protected override void OnFirstRun(Actor self)
		{
			attitude = autoTarget?.Stance ?? UnitStance.HoldFire;
			CessezLeFeu(self);
			QueueChild(move.MoveWithinRange(Target.FromActor(Gateau), porteeRepas, targetLineColor: Color.Pink));
		}

		protected override void OnLastRun(Actor self)
		{
			if (autoTarget != null && !self.IsDead)
				autoTarget.SetStance(self, attitude);
		}
	}
}
