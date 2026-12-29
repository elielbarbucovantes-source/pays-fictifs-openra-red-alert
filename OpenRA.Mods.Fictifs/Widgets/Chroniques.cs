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
using System.Diagnostics;
using System.IO;
using System.Linq;
using OpenRA.FileSystem;
using OpenRA.Graphics;
using OpenRA.Primitives;

namespace OpenRA.Mods.Fictifs.Widgets
{
	/// <summary>
	/// Chroniques des pays fictifs : citations des grands personnages (fichier « citation|attribution »,
	/// une par ligne, lignes « ; » ignorées). Partagées par l'écran de chargement et le salon.
	/// </summary>
	public static class Chroniques
	{
		public const string Fichier = "fictifs|chroniques.txt";

		public static List<(string Citation, string Auteur)> Charger(IReadOnlyFileSystem fs, string fichier)
		{
			var res = new List<(string, string)>();
			try
			{
				using (var flux = fs.Open(fichier))
				using (var lecteur = new StreamReader(flux))
				{
					string ligne;
					while ((ligne = lecteur.ReadLine()) != null)
					{
						ligne = ligne.Trim();
						if (ligne.Length == 0 || ligne.StartsWith(";"))
							continue;

						var parties = ligne.Split('|');
						res.Add((parties[0].Trim(), parties.Length > 1 ? parties[1].Trim() : ""));
					}
				}
			}
			catch (System.Exception e)
			{
				Log.Write("debug", $"Chroniques illisibles ({fichier}) : {e.Message}");
			}

			return res;
		}

		public static IEnumerable<string> Couper(string texte, SpriteFont police, int largeur)
		{
			if (string.IsNullOrEmpty(texte))
				yield break;

			var ligne = "";
			foreach (var mot in texte.Split(' '))
			{
				var essai = ligne.Length == 0 ? mot : ligne + " " + mot;
				if (ligne.Length > 0 && police.Measure(essai).X > largeur)
				{
					yield return ligne;
					ligne = mot;
				}
				else
					ligne = essai;
			}

			if (ligne.Length > 0)
				yield return ligne;
		}

		/// <summary>Lignes à dessiner : la citation en gras et blanc, l'attribution en gris.</summary>
		public static List<(string Texte, SpriteFont Police, Color Couleur)> Lignes(
			(string Citation, string Auteur) chronique, SpriteFont gras, SpriteFont normal, int largeur)
		{
			return Couper(chronique.Citation, gras, largeur).Select(l => (l, gras, Color.White))
				.Concat(Couper(chronique.Auteur, normal, largeur).Select(l => (l, normal, Color.FromArgb(200, 200, 200))))
				.ToList();
		}
	}

	/// <summary>Tire une citation au hasard et en change toutes les <see cref="Duree"/> secondes.</summary>
	public sealed class TirageChroniques
	{
		readonly List<(string Citation, string Auteur)> chroniques;
		readonly double duree;
		readonly Stopwatch chrono = new();
		int courante = -1;

		public TirageChroniques(List<(string Citation, string Auteur)> chroniques, double duree)
		{
			this.chroniques = chroniques;
			this.duree = duree;
		}

		public bool Vide => chroniques.Count == 0;

		public (string Citation, string Auteur) Courante()
		{
			if (courante < 0 || chrono.Elapsed.TotalSeconds >= duree)
			{
				var suivante = Game.CosmeticRandom.Next(chroniques.Count);
				if (chroniques.Count > 1 && suivante == courante)
					suivante = (suivante + 1) % chroniques.Count;

				courante = suivante;
				chrono.Restart();
			}

			return chroniques[courante];
		}
	}
}
