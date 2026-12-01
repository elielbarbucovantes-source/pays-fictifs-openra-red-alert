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
using OpenRA.Activities;
using OpenRA.Mods.Common.Activities;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Fictifs.Traits;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Activities
{
	// Travaux de l'ingénieur CPC : une case après l'autre, depuis une case voisine (ou la case
	// elle-même si c'est déjà un pont). Chaque case est payée au début de son chantier, et
	// remboursée si le chantier est interrompu.
	public abstract class TravauxCPC : Activity
	{
		protected readonly IngenieurCPC Ingenieur;
		protected readonly ReseauPontsCPC Reseau;
		protected readonly List<CPos> Cells;
		readonly Mobile mobile;
		readonly PlayerResources ressources;
		readonly HashSet<CPos> echecs = new();

		CPos? place;
		CPos cible;
		bool travail;
		int paye;

		protected TravauxCPC(Actor self, List<CPos> cells)
		{
			Ingenieur = self.Trait<IngenieurCPC>();
			Reseau = self.World.WorldActor.Trait<ReseauPontsCPC>();
			mobile = self.Trait<Mobile>();
			ressources = self.Owner.PlayerActor.Trait<PlayerResources>();
			Cells = cells;
		}

		protected abstract int Cout { get; }
		protected abstract int Delai { get; }

		// La case peut-elle (encore) recevoir ces travaux ?
		protected abstract bool Valable(CPos cell);

		// Fait le travail sur la case.
		protected abstract void Terminer(Actor self, CPos cell);

		// Cases dans l'ordre où les traiter : par défaut, la plus proche d'abord.
		protected virtual IEnumerable<CPos> Ordre(Actor self)
		{
			return Cells.OrderBy(c => (c - self.Location).LengthSquared);
		}

		// Les travaux doivent-ils s'arrêter si une case est inaccessible (pont : on ne saute pas une travée) ?
		protected virtual bool Sequentiel => false;

		protected virtual void Fini(Actor self) { }

		// Attendre qu'aucun navire (ou épave) ne soit sur la case avant d'y travailler.
		protected virtual bool AttendreCaseLibre => true;

		static bool APortee(CPos a, CPos b)
		{
			var d = a - b;
			return Math.Abs(d.X) <= 1 && Math.Abs(d.Y) <= 1;
		}

		public override bool Tick(Actor self)
		{
			if (IsCanceling)
			{
				Arreter(self, true);
				return true;
			}

			if (travail)
			{
				if (!Valable(cible) || !APortee(self.Location, cible))
				{
					Arreter(self, true);
					return false;
				}

				// Navire ou épave sur la case : on attend qu'elle se libère.
				if (AttendreCaseLibre && Reseau.Encombree(cible))
					return false;

				if (paye == 0)
				{
					if (!ressources.TakeCash(Cout, true))
						return false;

					paye = Cout;
				}

				if (++Ingenieur.Progress < Delai)
					return false;

				paye = 0;
				Arreter(self, false);
				Cells.Remove(cible);
				Terminer(self, cible);
				return false;
			}

			Cells.RemoveAll(c => !Valable(c));
			if (Cells.Count == 0)
			{
				Fini(self);
				return true;
			}

			foreach (var c in Ordre(self).ToList())
			{
				if (APortee(self.Location, c) && PeutSeTenir(self, self.Location, c))
				{
					cible = c;
					place = null;
					echecs.Clear();
					travail = true;
					Ingenieur.Progress = 0;
					Ingenieur.Delai = Delai;
					if (c != self.Location)
						QueueChild(new Turn(self, (self.World.Map.CenterOfCell(c) - self.CenterPosition).Yaw));

					return false;
				}

				// Le déplacement précédent n'a pas abouti : on essaie une autre case.
				if (place.HasValue && self.Location != place.Value)
					echecs.Add(place.Value);

				var p = ChoisirPlace(self, c);
				if (p != null)
				{
					place = p;
					QueueChild(mobile.MoveTo(p.Value, 0));
					return false;
				}

				if (Sequentiel)
					break;
			}

			TextNotificationsManager.AddTransientLine(Ingenieur.Info.InaccessibleTextNotification, self.Owner);
			return true;
		}

		// L'ingénieur peut travailler depuis cette case : sur la case elle-même seulement si c'est déjà un pont.
		bool PeutSeTenir(Actor self, CPos depuis, CPos cell)
		{
			if (depuis == cell && !Reseau.APont(cell))
				return false;

			return depuis == self.Location || mobile.CanEnterCell(depuis, self, BlockedByActor.Immovable);
		}

		CPos? ChoisirPlace(Actor self, CPos cell)
		{
			CPos? meilleure = null;
			var meilleurScore = int.MaxValue;
			for (var dy = -1; dy <= 1; dy++)
			{
				for (var dx = -1; dx <= 1; dx++)
				{
					var c = cell + new CVec(dx, dy);
					if (echecs.Contains(c) || !self.World.Map.Contains(c) || !PeutSeTenir(self, c, cell))
						continue;

					var score = (c - self.Location).LengthSquared;
					if (score < meilleurScore)
					{
						meilleurScore = score;
						meilleure = c;
					}
				}
			}

			return meilleure;
		}

		void Arreter(Actor self, bool rembourser)
		{
			if (rembourser && paye > 0)
				ressources.GiveCash(paye);

			paye = 0;
			travail = false;
			Ingenieur.Progress = -1;
		}

		public override IEnumerable<TargetLineNode> TargetLineNodes(Actor self)
		{
			if (Cells.Count == 0)
				yield break;

			var color = Ingenieur.Info.TargetLineColor;
			yield return new TargetLineNode(Target.FromCell(self.World, Cells[0]), color);
			foreach (var c in Cells.Skip(1))
				yield return new TargetLineNode(Target.FromCell(self.World, c), color, tile: Ingenieur.Tile);
		}
	}

	// Pont : travée après travée, depuis la rive ; l'ingénieur avance sur le pont à mesure qu'il le construit.
	public class ConstruirePontCPC : TravauxCPC
	{
		readonly Dictionary<CPos, bool> nordSud = new();

		// nordSudGlobal : sens du tracé entier, pour les travées sans voisine directe dans la liste
		// (pont coupé qu'on complète, tracé en diagonale).
		public ConstruirePontCPC(Actor self, List<CPos> cells, bool nordSudGlobal)
			: base(self, cells)
		{
			for (var i = 0; i < cells.Count; i++)
			{
				bool? sens = null;
				foreach (var j in new[] { i - 1, i + 1 })
				{
					if (j < 0 || j >= cells.Count || sens.HasValue)
						continue;

					var d = cells[j] - cells[i];
					if (Math.Abs(d.X) + Math.Abs(d.Y) == 1)
						sens = d.X == 0;
				}

				nordSud[cells[i]] = sens ?? nordSudGlobal;
			}
		}

		protected override int Cout => Ingenieur.Info.CoutTravee;
		protected override int Delai => Ingenieur.Info.DelaiTravee;
		protected override bool Sequentiel => true;

		protected override IEnumerable<CPos> Ordre(Actor self) { return Cells; }

		protected override bool Valable(CPos cell) { return Reseau.PeutPonter(cell); }

		protected override void Terminer(Actor self, CPos cell)
		{
			var owner = self.Owner;
			var type = Ingenieur.Info.TraveePont;
			var ns = nordSud[cell];
			self.World.AddFrameEndTask(w =>
			{
				if (!Reseau.PeutPonter(cell))
					return;

				w.CreateActor(type, new TypeDictionary
				{
					new LocationInit(cell),
					new OwnerInit(owner),
					new SensPontInit(ns),
				});
			});
		}

		protected override void Fini(Actor self)
		{
			TextNotificationsManager.AddTransientLine(Ingenieur.Info.PontTermineTextNotification, self.Owner);
		}
	}

	// Bétonnage : de la côte vers le large, la case accessible la plus proche d'abord.
	public class BetonnerCPC : TravauxCPC
	{
		public BetonnerCPC(Actor self, List<CPos> cells)
			: base(self, cells) { }

		protected override int Cout => Ingenieur.Info.CoutBeton;
		protected override int Delai => Ingenieur.Info.DelaiBeton;

		protected override bool Valable(CPos cell) { return Reseau.PeutBetonner(cell); }

		// Les cases encombrées (navires) en dernier.
		protected override IEnumerable<CPos> Ordre(Actor self)
		{
			return Cells.OrderBy(c => Reseau.Encombree(c) ? 1 : 0).ThenBy(c => (c - self.Location).LengthSquared);
		}

		protected override void Terminer(Actor self, CPos cell) { Reseau.Betonner(cell); }
	}

	// Amélioration d'un pont : travée après travée, en marchant dessus.
	public class AmeliorerPontCPC : TravauxCPC
	{
		readonly NiveauPont niveau;

		public AmeliorerPontCPC(Actor self, List<CPos> cells, NiveauPont niveau)
			: base(self, cells)
		{
			this.niveau = niveau;
		}

		protected override bool AttendreCaseLibre => false;

		protected override int Cout => niveau == NiveauPont.Ferroviaire ? Ingenieur.Info.CoutFerroviaire : Ingenieur.Info.CoutFortifie;
		protected override int Delai => niveau == NiveauPont.Ferroviaire ? Ingenieur.Info.DelaiFerroviaire : Ingenieur.Info.DelaiFortifie;

		TraveePontCPC Travee(Actor self, CPos cell)
		{
			var t = Reseau.TraveeEn(cell);
			return t != null && t.Self.Owner == self.Owner ? t : null;
		}

		protected override bool Valable(CPos cell)
		{
			var t = Reseau.TraveeEn(cell);
			return t != null && t.PeutAmeliorer(niveau);
		}

		protected override void Terminer(Actor self, CPos cell)
		{
			Travee(self, cell)?.Ameliorer(niveau);
		}
	}
}
