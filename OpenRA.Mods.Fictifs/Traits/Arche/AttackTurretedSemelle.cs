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
using System.Linq;
using OpenRA.Mods.Common.Traits;
using OpenRA.Traits;

namespace OpenRA.Mods.Fictifs.Traits
{
	// Unique trait d'attaque de la Semelle céleste. Le moteur (AttackFollow.AttackActivity)
	// exige UN SEUL AttackFollow par acteur : deux AttackTurreted faisaient planter toute la
	// partie au premier ordre d'attaque. Celui-ci liste toutes les tourelles dans Info.Turrets
	// (Turreted s'en sert pour retrouver son trait d'attaque, donc CanonsArche peut orienter
	// les railguns), mais ne fait viser que les tourelles non pilotées par CanonsArche.
	[Desc("AttackTurreted that lists extra turrets (so other traits can aim them) without aiming them itself.")]
	public class AttackTurretedSemelleInfo : AttackTurretedInfo
	{
		[Desc("Turrets driven by another trait (CanonsArche): never aimed by normal attacks.")]
		public readonly string[] PilotedTurrets = Array.Empty<string>();

		public override object Create(ActorInitializer init) { return new AttackTurretedSemelle(init.Self, this); }
	}

	public class AttackTurretedSemelle : AttackTurreted
	{
		public AttackTurretedSemelle(Actor self, AttackTurretedSemelleInfo info)
			: base(self, info)
		{
			// AttackTurreted.CanAttack ne fait tourner que les tourelles de ce tableau.
			// Info.Turrets garde toutes les tourelles pour la recherche dans Turreted.
			turrets = turrets.Where(t => !info.PilotedTurrets.Contains(t.Info.Turret)).ToArray();
		}
	}
}
