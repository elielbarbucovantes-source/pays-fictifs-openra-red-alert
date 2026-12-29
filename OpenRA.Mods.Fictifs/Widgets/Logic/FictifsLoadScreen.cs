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
using OpenRA.Graphics;
using OpenRA.Mods.Common.LoadScreens;
using OpenRA.Primitives;
using OpenRA.Mods.Common.Widgets;
using OpenRA.Mods.Fictifs.Succes;
using OpenRA.Mods.Fictifs.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets.Logic
{
	/// <summary>
	/// Écran de chargement du mod : celui de Red Alert (logo et bande), plus les chroniques des pays
	/// fictifs : citations des grands personnages de chaque pays, tirées au hasard dans le fichier
	/// « Chroniques » (une par ligne : citation|attribution), qui changent toutes les 9 secondes.
	/// Il fixe aussi la version du mod (ModVersion) dès le démarrage du jeu, avant tout menu et toute
	/// connexion : la version annoncée au serveur ne dépend plus de l'affichage du menu principal.
	/// </summary>
	public sealed class FictifsLoadScreen : SheetLoadScreen
	{
		const double DureeCitation = 9;

		Rectangle stripeRect;
		float2 logoPos;
		Sprite stripe, logo;
		Sheet lastSheet;
		int lastDensity;
		Size lastResolution;

		readonly List<(string Citation, string Auteur)> chroniques = new();
		TirageChroniques tirage;

		public override void Init(ModData modData, Dictionary<string, string> info)
		{
			ModVersion.Apply(modData);
			base.Init(modData, info);

			if (info.TryGetValue("Chroniques", out var fichier))
				chroniques.AddRange(Chroniques.Charger(modData.DefaultFileSystem, fichier));

			if (chroniques.Count == 0 && info.TryGetValue("Text", out var texte))
				chroniques.AddRange(texte.Split(',').Select(t => (t.Trim(), "")));

			if (chroniques.Count == 0)
				chroniques.Add(("Chargement...", ""));
		}

		public override void DisplayInner(Renderer r, Sheet s, int density)
		{
			if (s != lastSheet || density != lastDensity)
			{
				lastSheet = s;
				lastDensity = density;
				logo = CreateSprite(s, density, new Rectangle(0, 0, 256, 256));
				stripe = CreateSprite(s, density, new Rectangle(258, 0, 253, 256));
			}

			if (r.Resolution != lastResolution)
			{
				lastResolution = r.Resolution;
				stripeRect = new Rectangle(0, lastResolution.Height / 2 - 128, lastResolution.Width, 256);
				logoPos = new float2(lastResolution.Width / 2 - 128, lastResolution.Height / 2 - 128);
			}

			if (stripe != null)
				WidgetUtils.FillRectWithSprite(stripeRect, stripe);

			if (logo != null)
				r.RgbaSpriteRenderer.DrawSprite(logo, logoPos);

			if (r.Fonts == null || !r.Fonts.TryGetValue("Bold", out var gras) || !r.Fonts.TryGetValue("Regular", out var normal))
				return;

			tirage ??= new TirageChroniques(chroniques, DureeCitation);

			// Citation en gras, attribution en dessous, centrées sous la bande.
			var largeur = System.Math.Min(900, r.Resolution.Width - 80);
			var chronique = tirage.Courante();
			StockSucces.NoterCitation(chronique.Citation);
			var lignes = Chroniques.Lignes(chronique, gras, normal, largeur);

			var hauteur = 20;
			var y = r.Resolution.Height - 24 - lignes.Count * hauteur;
			foreach (var (texte, police, couleur) in lignes)
			{
				var taille = police.Measure(texte);
				police.DrawText(texte, new float2((r.Resolution.Width - taille.X) / 2, y), couleur);
				y += hauteur;
			}
		}
	}
}
