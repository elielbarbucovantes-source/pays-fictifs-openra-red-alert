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
using OpenRA.Mods.Common.Widgets;
using OpenRA.Mods.Fictifs.Succes;
using OpenRA.Mods.Fictifs.Traits;
using OpenRA.Primitives;
using OpenRA.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets.Logic
{
	/// <summary>
	/// Étoile en haut à gauche pendant la partie : avancement en direct de chaque succès, les plus
	/// proches d'abord. Affichage seulement : aucun ordre, rien de synchronisé, et la partie continue.
	/// L'ordre de la liste est fixé à l'ouverture et à chaque clic sur une catégorie ; les chiffres
	/// avancent tout seuls. Un succès secret n'apparaît qu'une fois obtenu, comme dans le menu.
	/// </summary>
	public class SuccesPartieLogic : ChromeLogic
	{
		const string Proches = "Les plus proches";
		const string Tous = "Tous";
		const int Intervalle = 1000;

		static readonly Color Or = Color.FromArgb(255, 208, 64);
		static readonly Color Gris = Color.FromArgb(205, 205, 205);
		static readonly Color Eteint = Color.FromArgb(140, 135, 130);

		readonly SuiviSucces suivi;
		readonly ScrollPanelWidget liste;
		readonly Widget modele;
		readonly Dictionary<string, AvancementPartie> etats = new();

		string categorie = Proches;
		string titre = "";
		bool ouvert;
		long prochain;

		static IEnumerable<DefinitionSucces> Visibles => CatalogueSucces.Tous.Where(s => !s.Secret || StockSucces.Debloque(s.Id));

		[ObjectCreator.UseCtor]
		public SuccesPartieLogic(Widget widget, World world)
		{
			suivi = world.WorldActor.TraitOrDefault<SuiviSucces>();
			widget.IsVisible = () => suivi != null && suivi.Suivi;

			var panneau = widget.Get("SUCCES_PANNEAU");
			panneau.IsVisible = () => ouvert;
			liste = panneau.Get<ScrollPanelWidget>("LISTE");
			modele = liste.Get("SUCCES_MODELE");
			liste.RemoveChildren();

			var bouton = widget.Get<ButtonWidget>("SUCCES_BOUTON");
			bouton.IsHighlighted = () => ouvert;
			bouton.OnClick = () =>
			{
				ouvert = !ouvert;
				if (ouvert)
					Afficher(categorie);
			};

			panneau.Get<ButtonWidget>("FERMER").OnClick = () => ouvert = false;
			panneau.Get<LabelWidget>("TITRE").GetText = () => titre;
			panneau.Get<LabelWidget>("AIDE").GetText = () => suivi.Triche
				? "Menu debug utilisé : aucun succès ne sera reçu dans cette partie."
				: "« Au total » : toutes vos parties. Les succès secrets restent cachés.";

			var categories = panneau.Get("CATEGORIES");
			var boutonModele = categories.Get<ButtonWidget>("CATEGORIE_MODELE");
			categories.RemoveChild(boutonModele);
			var y = 0;
			foreach (var c in new[] { Proches, Tous }.Concat(CatalogueSucces.Tous.Select(s => s.Categorie).Distinct()))
			{
				var b = (ButtonWidget)boutonModele.Clone();
				b.Bounds = new Rectangle(0, y, b.Bounds.Width, b.Bounds.Height);
				b.GetText = () => c;
				b.IsHighlighted = () => categorie == c;
				b.OnClick = () => Afficher(c);
				categories.AddChild(b);
				y += b.Bounds.Height + 6;
			}
		}

		public override void Tick()
		{
			if (ouvert && Game.RunTime >= prochain)
				Actualiser();
		}

		void Actualiser()
		{
			prochain = Game.RunTime + Intervalle;
			var total = 0;
			var obtenus = 0;
			foreach (var s in Visibles)
			{
				var etat = suivi.Avancement(s);
				etats[s.Id] = etat;
				total++;
				if (etat.Stade == StadeSucces.Obtenu)
					obtenus++;
			}

			titre = $"Succès : {obtenus} / {total}";
		}

		void Afficher(string cat)
		{
			categorie = cat;
			Actualiser();
			liste.RemoveChildren();

			var choix = Visibles.Where(s => etats.ContainsKey(s.Id));
			if (cat == Proches)
				choix = choix.Where(s => etats[s.Id].Stade is StadeSucces.EnCours or StadeSucces.ResteLaFin && etats[s.Id].Part > 0);
			else if (cat != Tous)
				choix = choix.Where(s => s.Categorie == cat);

			// À faire (le plus avancé d'abord), puis impossibles dans cette partie, puis déjà obtenus.
			foreach (var s in choix
				.OrderBy(s => etats[s.Id].Stade == StadeSucces.Obtenu ? 2 : etats[s.Id].Stade == StadeSucces.Impossible ? 1 : 0)
				.ThenByDescending(s => etats[s.Id].Part))
				AjouterLigne(s);

			liste.ScrollToTop();
		}

		void AjouterLigne(DefinitionSucces s)
		{
			var ligne = modele.Clone();
			bool Obtenu() => etats[s.Id].Stade == StadeSucces.Obtenu;
			bool Impossible() => etats[s.Id].Stade == StadeSucces.Impossible;

			ligne.Get<ImageWidget>("INSIGNE").IsVisible = Obtenu;

			var nom = ligne.Get<LabelWidget>("NOM");
			var texteNom = WidgetUtils.TruncateText(s.Titre, nom.Bounds.Width, Game.Renderer.Fonts[nom.Font]);
			nom.GetText = () => texteNom;
			nom.GetColor = () => Obtenu() ? Or : Impossible() ? Eteint : Color.White;

			var objectif = ligne.Get<LabelWidget>("OBJECTIF");
			var y = SuccesLogic.Remplir(objectif, s.Objectif, 23, Gris);
			objectif.GetColor = () => Impossible() ? Eteint : Gris;

			var etat = ligne.Get<LabelWidget>("ETAT");
			etat.GetText = () => Obtenu() ? "Obtenu" : etats[s.Id].Texte;
			etat.GetColor = () => Obtenu() || etats[s.Id].Stade == StadeSucces.ResteLaFin ? Or : Impossible() ? Eteint : Gris;

			var barre = ligne.Get<ProgressBarWidget>("BARRE");
			barre.GetPercentage = () => (int)(etats[s.Id].Part * 100);
			barre.IsVisible = () => etats[s.Id].Stade == StadeSucces.EnCours;

			ligne.Bounds = new Rectangle(ligne.Bounds.X, ligne.Bounds.Y, ligne.Bounds.Width, System.Math.Max(y, 42) + 4);
			liste.AddChild(ligne);
		}
	}
}
