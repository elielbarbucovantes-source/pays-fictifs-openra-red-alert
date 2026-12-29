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

using OpenRA.Mods.Fictifs.Succes;
using OpenRA.Primitives;
using OpenRA.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets
{
	/// <summary>
	/// Chroniques du salon : une citation des grands personnages des pays fictifs, centrée en bas de
	/// l'écran, sous le panneau parent, qui change toutes les <see cref="Duree"/> secondes. Elle n'est
	/// affichée que s'il y a la place entre le bas du panneau parent et le bas de l'écran.
	/// </summary>
	public class ChroniquesWidget : Widget
	{
		public readonly string Fichier = Chroniques.Fichier;
		public readonly double Duree = 12;
		public readonly int Interligne = 20;
		public readonly int MargeBas = 16;
		public readonly int LargeurMax = 900;

		TirageChroniques tirageCharge;

		TirageChroniques Tirage =>
			tirageCharge ??= new TirageChroniques(Chroniques.Charger(Game.ModData.DefaultFileSystem, Fichier), Duree);

		public override void Draw()
		{
			if (Tirage.Vide || !Game.Renderer.Fonts.TryGetValue("Bold", out var gras)
				|| !Game.Renderer.Fonts.TryGetValue("Regular", out var normal))
				return;

			var ecran = new Rectangle(0, 0, Game.Renderer.Resolution.Width, Game.Renderer.Resolution.Height);
			var largeur = System.Math.Min(LargeurMax, ecran.Width - 80);
			var chronique = Tirage.Courante();
			var lignes = Chroniques.Lignes(chronique, gras, normal, largeur);

			// Sous le panneau parent : si la place manque, on n'affiche rien plutôt que de le recouvrir.
			var basPanneau = Parent != null ? Parent.RenderBounds.Bottom : 0;
			var y = ecran.Bottom - MargeBas - lignes.Count * Interligne;
			if (y < basPanneau + 8)
				return;

			if (StockSucces.NoterCitation(chronique.Citation))
				StockSucces.VerifierCitations();

			foreach (var (texte, police, couleur) in lignes)
			{
				var taille = police.Measure(texte);
				police.DrawTextWithContrast(texte, new float2(ecran.Left + (ecran.Width - taille.X) / 2, y),
					couleur, Color.Black, 1);
				y += Interligne;
			}
		}
	}
}
