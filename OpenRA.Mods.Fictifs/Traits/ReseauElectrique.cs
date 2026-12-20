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
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Réseau électrique : transformateurs reliés par des lignes haute tension (segments posés
	// comme des murs, 4-voisinage). Les lignes de tous les joueurs se raccordent entre elles :
	// c'est ainsi que l'on relie sa base à celle d'un allié ou d'un ennemi en trêve. Les contrats
	// de vente d'énergie (Diplomatie) font passer la puissance d'un transformateur à l'autre.

	[Desc("High-voltage line segment of the electric network.")]
	public class LigneHTInfo : TraitInfo<LigneHT> { }

	public class LigneHT { }

	[Desc("Electric transformer: sends or receives the energy of the contracts signed in the diplomacy panel.",
		"Needs a Power trait with Amount 1 that requires " + nameof(TransformateurInfo.Condition) + ".")]
	public class TransformateurInfo : ConditionalTraitInfo
	{
		[GrantedConditionReference]
		[FieldLoader.Require]
		[Desc("Condition granted while energy flows through this transformer (enables its Power trait).")]
		public readonly string Condition = null;

		public override object Create(ActorInitializer init) { return new Transformateur(this); }
	}

	public class Transformateur : ConditionalTrait<TransformateurInfo>, IPowerModifier
	{
		int token = Actor.InvalidConditionToken;

		public Transformateur(TransformateurInfo info)
			: base(info) { }

		// Puissance qui passe : positive si l'on reçoit, négative si l'on envoie.
		public int Flux { get; private set; }

		public void DefinirFlux(Actor self, int flux)
		{
			if (flux == Flux)
				return;

			Flux = flux;
			if (flux != 0 && token == Actor.InvalidConditionToken)
				token = self.GrantCondition(Info.Condition);
			else if (flux == 0 && token != Actor.InvalidConditionToken)
				token = self.RevokeCondition(token);

			self.Owner.PlayerActor.TraitOrDefault<PowerManager>()?.UpdateActor(self);
		}

		// Le trait Power vaut 1 : ce modificateur le porte à Flux.
		int IPowerModifier.GetPowerModifier() { return Flux * 100; }

		protected override void TraitDisabled(Actor self) { DefinirFlux(self, 0); }
	}

	public static class ReseauElectrique
	{
		static readonly CVec[] Directions = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };

		// Numéro de composante connexe de chaque transformateur (lignes de tous les joueurs).
		public static Dictionary<Actor, int> Composantes(World world, IEnumerable<Actor> transformateurs)
		{
			var lignes = new HashSet<CPos>();
			foreach (var l in world.ActorsWithTrait<LigneHT>())
				if (!l.Actor.IsDead && l.Actor.IsInWorld)
					lignes.Add(l.Actor.Location);

			var liste = transformateurs.ToList();
			var caseDe = new Dictionary<CPos, Actor>();
			foreach (var t in liste)
				foreach (var (cell, _) in t.OccupiesSpace.OccupiedCells())
					caseDe[cell] = t;

			var resultat = new Dictionary<Actor, int>();
			var numero = 0;
			foreach (var depart in liste)
			{
				if (resultat.ContainsKey(depart))
					continue;

				numero++;
				var vues = new HashSet<CPos>();
				var file = new Queue<CPos>();
				void Entrer(Actor t)
				{
					resultat[t] = numero;
					foreach (var (cell, _) in t.OccupiesSpace.OccupiedCells())
						if (vues.Add(cell))
							file.Enqueue(cell);
				}

				Entrer(depart);
				while (file.Count > 0)
				{
					var cell = file.Dequeue();
					foreach (var dir in Directions)
					{
						var next = cell + dir;
						if (vues.Contains(next))
							continue;

						if (caseDe.TryGetValue(next, out var t))
						{
							if (!resultat.ContainsKey(t))
								Entrer(t);
						}
						else if (lignes.Contains(next))
						{
							vues.Add(next);
							file.Enqueue(next);
						}
					}
				}
			}

			return resultat;
		}

		// Transformateurs du joueur reliés à au moins un transformateur d'un autre joueur.
		public static bool RelieA(World world, Player a, Player b)
		{
			var transfos = world.ActorsWithTrait<Transformateur>()
				.Where(t => !t.Actor.IsDead && t.Actor.IsInWorld && !t.Trait.IsTraitDisabled)
				.Select(t => t.Actor).ToList();
			var c = Composantes(world, transfos);
			return transfos.Where(t => t.Owner == a).Any(ta => transfos.Any(tb => tb.Owner == b && c[tb] == c[ta]));
		}
	}
}
