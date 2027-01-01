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
	/// <summary>Bouton « Succès » du menu principal, avec le nombre de succès pas encore vus.</summary>
	public class SuccesBoutonLogic : ChromeLogic
	{
		[ObjectCreator.UseCtor]
		public SuccesBoutonLogic(ButtonWidget widget)
		{
			StockSucces.VerifierCitations();
			StockSucces.VerifierOfferts();
			widget.GetText = () => StockSucces.NonVus > 0 ? $"Succès ({StockSucces.NonVus} new)" : "Succès";
			widget.OnClick = () =>
			{
				// Le menu reste en place derrière la fenêtre : on le masque le temps de l'écran.
				var masques = new[] { widget.Parent.Parent, Ui.Root.GetOrNull("NEWS_BG") }.Where(w => w != null).ToArray();
				var visibles = masques.Select(w => w.IsVisible).ToArray();
				foreach (var w in masques)
					w.IsVisible = () => false;

				Ui.OpenWindow("SUCCES_PANEL", new WidgetArgs
				{
					{
						"onExit", () =>
						{
							for (var i = 0; i < masques.Length; i++)
								masques[i].IsVisible = visibles[i];
						}
					}
				});
			};
		}
	}

	/// <summary>
	/// Écran des succès : catégories à gauche, liste et avancement à droite.
	/// Les titres de partie (TitresPartie) ont leur catégorie, à part : ils ne comptent pas dans le total.
	/// Un succès secret n'apparaît, dans la liste comme dans les totaux, qu'une fois obtenu.
	/// </summary>
	public class SuccesLogic : ChromeLogic
	{
		const string CategorieTitres = "Titres";
		const string CategorieRecords = "Records";

		static readonly Color Or = Color.FromArgb(255, 208, 64);
		static readonly Color Gris = Color.FromArgb(205, 205, 205);
		static readonly Color Sombre = Color.FromArgb(175, 165, 160);

		static readonly Dictionary<string, string> Drapeaux = new()
		{
			{ "Elielistan", "elielistan" },
			{ "Rubénie", "rubenie" },
			{ "Australouis", "australouis" },
			{ "Ananthanie", "ananthanie" },
			{ "Fétichistan", "fetichistan" },
		};

		readonly ScrollPanelWidget liste;
		readonly Widget modele;
		readonly HashSet<string> nouveaux;
		string categorie;

		static List<DefinitionSucces> Visibles => CatalogueSucces.Tous.Where(s => !s.Secret || StockSucces.Debloque(s.Id)).ToList();

		[ObjectCreator.UseCtor]
		public SuccesLogic(Widget widget, System.Action onExit)
		{
			var tous = Visibles;
			nouveaux = tous.Where(s => StockSucces.EstNouveau(s.Id)).Select(s => s.Id).ToHashSet();
			StockSucces.ToutVu();

			liste = widget.Get<ScrollPanelWidget>("LISTE");
			modele = liste.Get("SUCCES_MODELE");

			var faits = tous.Count(s => StockSucces.Debloque(s.Id));
			var part = tous.Count > 0 ? faits * 100 / tous.Count : 0;
			widget.Get<ProgressBarWidget>("BARRE_TOTAL").Percentage = part;
			widget.Get<LabelWidget>("TEXTE_TOTAL").Text = $"{faits} / {tous.Count} succès ({part} %)";
			var resteSecrets = tous.Count < CatalogueSucces.Tous.Count;
			widget.Get<LabelWidget>("AIDE").Text = "Escarmouches et parties en ligne, sans menu debug." + (resteSecrets ? " Des succès secrets se cachent encore..." : "");

			var categories = widget.Get("CATEGORIES");
			var bouton = categories.Get<ButtonWidget>("CATEGORIE_MODELE");
			categories.RemoveChild(bouton);
			var y = 0;
			foreach (var c in new string[] { null }.Concat(tous.Select(s => s.Categorie).Distinct()))
			{
				var membres = tous.Where(s => c == null || s.Categorie == c).ToList();
				AjouterBouton(c, $"{c ?? "Tous"}  {membres.Count(s => StockSucces.Debloque(s.Id))}/{membres.Count}");
			}

			AjouterBouton(CategorieTitres, $"{CategorieTitres}  {TitresPartie.Titres.Count(t => StockSucces.Carriere(t.Compteur) > 0)}/{TitresPartie.Titres.Length}");

			if (StockRecords.Tous.Count > 0)
				AjouterBouton(CategorieRecords, $"{CategorieRecords}  {StockRecords.Tous.Count(r => StockRecords.Battu(r) != null)}/{StockRecords.Tous.Count}");

			void AjouterBouton(string cat, string texte)
			{
				var b = (ButtonWidget)bouton.Clone();
				b.Bounds = new Rectangle(0, y, b.Bounds.Width, b.Bounds.Height);
				b.GetText = () => texte;
				b.IsHighlighted = () => categorie == cat;
				b.OnClick = () => Afficher(cat);
				categories.AddChild(b);
				y += b.Bounds.Height + 6;
			}

			widget.Get<ButtonWidget>("FERMER").OnClick = () =>
			{
				Ui.CloseWindow();
				onExit();
			};

			Afficher(null);
		}

		internal static int Remplir(LabelWidget label, string texte, int y, Color couleur)
		{
			var police = Game.Renderer.Fonts[label.Font];
			var coupe = WidgetUtils.WrapText(texte, label.Bounds.Width, police);
			var hauteur = police.Measure(coupe).Y;
			label.GetText = () => coupe;
			label.GetColor = () => couleur;
			label.Bounds = new Rectangle(label.Bounds.X, y, label.Bounds.Width, hauteur);
			return y + hauteur + 4;
		}

		void Afficher(string cat)
		{
			categorie = cat;
			liste.RemoveChildren();
			if (cat == CategorieTitres)
			{
				AfficherTitres();
				liste.ScrollToTop();
				return;
			}

			if (cat == CategorieRecords)
			{
				AfficherRecords();
				liste.ScrollToTop();
				return;
			}

			foreach (var s in Visibles.Where(s => cat == null || s.Categorie == cat))
			{
				var debloque = StockSucces.Debloque(s.Id);
				var titre = s.Secret ? s.Titre + "  (secret)" : s.Titre;
				if (cat == null && Drapeaux.ContainsKey(s.Categorie))
					titre += $"  [{s.Categorie}]";
				if (nouveaux.Contains(s.Id))
					titre += "  — NEW";

				var (part, texte) = StockSucces.Avancement(s);
				var date = StockSucces.Date(s.Id);
				var etat = date != null ? date.Value.ToString("dd/MM/yyyy") : texte ?? "";
				AjouterLigne(titre, s.Texte, s.Objectif, etat, debloque, !debloque && texte != null ? (int)(part * 100) : null);
			}

			liste.ScrollToTop();
		}

		// Un titre n'apparaît qu'une fois décroché ; la dernière ligne dit combien il en reste.
		void AfficherTitres()
		{
			var reste = 0;
			foreach (var t in TitresPartie.Titres)
			{
				var fois = StockSucces.Carriere(t.Compteur);
				if (fois > 0)
					AjouterLigne(t.Nom, char.ToUpper(t.Raison[0]) + t.Raison[1..] + ".", t.Equipe ? "Titre d'équipe" : "Titre de la partie",
						$"{fois} fois", true, null);
				else
					reste++;
			}

			if (reste > 0)
				AjouterLigne(reste == 1 ? "Encore 1 titre à décrocher" : $"Encore {reste} titres à décrocher",
					"Les titres se gagnent en pleine partie, à partir de 3 minutes.", "Certains demandent d'avoir un allié.", "", false, null);
		}

		// Une ligne dorée : record du jeu battu sur ce PC.
		void AfficherRecords()
		{
			foreach (var r in StockRecords.Tous)
			{
				var (valeur, joueur) = StockRecords.ABattre(r);
				var battu = StockRecords.Battu(r);
				var perso = StockRecords.Perso(r);
				var detail = perso != null ? $"Votre meilleure partie : {StockRecords.Texte(r, perso.Valeur)}" : "Pas encore de partie à comparer";
				if (battu != null)
					detail += $"  -  ancien record : {StockRecords.Texte(r, r.Valeur)} ({r.Joueur})";

				var part = perso == null || valeur <= 0 ? 0 : (int)System.Math.Min(100, perso.Valeur * 100 / valeur);
				AjouterLigne($"{r.Titre} : {joueur}", r.Texte, detail, $"{StockRecords.Texte(r, valeur)}", battu != null, part);
			}
		}

		void AjouterLigne(string titre, string texte, string detail, string texteEtat, bool obtenu, int? pourcent)
		{
			var ligne = modele.Clone();
			ligne.Get<ImageWidget>("INSIGNE").IsVisible = () => obtenu;

			var nom = ligne.Get<LabelWidget>("NOM");
			nom.GetText = () => titre;
			nom.GetColor = () => obtenu ? Or : Color.White;

			var y = Remplir(ligne.Get<LabelWidget>("TEXTE"), texte, 25, obtenu ? Color.White : Gris);
			y = Remplir(ligne.Get<LabelWidget>("OBJECTIF"), detail, y, obtenu ? Gris : Sombre);

			var etat = ligne.Get<LabelWidget>("ETAT");
			etat.GetText = () => texteEtat;
			etat.GetColor = () => obtenu ? Or : Gris;

			var barre = ligne.Get<ProgressBarWidget>("BARRE");
			barre.GetPercentage = () => pourcent ?? 0;
			barre.IsVisible = () => pourcent != null;

			ligne.Bounds = new Rectangle(ligne.Bounds.X, ligne.Bounds.Y, ligne.Bounds.Width, y + 6);
			liste.AddChild(ligne);
		}
	}

	/// <summary>Bandeau affiché quelques secondes en partie quand un succès est débloqué.</summary>
	public class SuccesAnnonceLogic : ChromeLogic
	{
		const int Duree = 6000;

		readonly World world;
		readonly LabelWidget titre;
		readonly LabelWidget texte;
		Annonce affiche;
		long fin;

		[ObjectCreator.UseCtor]
		public SuccesAnnonceLogic(Widget widget, World world)
		{
			this.world = world;
			titre = widget.Get<LabelWidget>("TITRE");
			texte = widget.Get<LabelWidget>("TEXTE");
			// Seul le fond est masqué : un widget invisible ne reçoit plus Tick.
			widget.Get("FOND").IsVisible = () => affiche != null;
			widget.Get<LabelWidget>("ENTETE").GetText = () => affiche?.Entete ?? "";
			titre.GetText = () => affiche?.Titre ?? "";
			texte.GetText = () => affiche == null ? "" : WidgetUtils.TruncateText(affiche.Texte, texte.Bounds.Width, Game.Renderer.Fonts[texte.Font]);

			// Ceux gagnés en quittant la partie précédente se voient dans le menu.
			StockSucces.Annonces.Clear();
		}

		public override void Tick()
		{
			if (affiche != null && Game.RunTime >= fin)
				affiche = null;

			if (affiche != null || StockSucces.Annonces.Count == 0)
				return;

			affiche = StockSucces.Annonces.Dequeue();
			fin = Game.RunTime + Duree;
			Game.Sound.PlayNotification(world.Map.Rules, null, "Sounds", "Beacon", null);
		}
	}
}
