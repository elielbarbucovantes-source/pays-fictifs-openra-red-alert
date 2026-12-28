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
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Widgets;
using OpenRA.Mods.Fictifs.Traits;
using OpenRA.Primitives;
using OpenRA.Widgets;

namespace OpenRA.Mods.Fictifs.Widgets.Logic
{
	// Drapeau blanc en haut à gauche : panneau de diplomatie (Traits/World/Diplomatie.cs).
	// Une ligne par joueur : cessez-le-feu (proposer, accepter, rompre) puis énergie
	// (proposer une vente, accepter, arrêter). Le panneau s'ouvre seul quand on reçoit
	// une proposition.
	public class DiplomatieLogic : ChromeLogic
	{
		const int Espacement = 4;

		readonly World world;
		readonly Widget panneau;
		readonly Widget lignes;
		readonly Widget modele;
		readonly Widget bas;
		readonly int lignesY;
		readonly int panneauBas;
		readonly Dictionary<Player, int> brouillons = new();

		bool ouvert;
		int recuesAvant;
		List<Player> affiches = new();

		Player Moi => world.LocalPlayer;

		Diplomatie D => world.WorldActor.TraitOrDefault<Diplomatie>();

		bool Utilisable => Moi != null && !Moi.Spectating && Moi.WinState == WinState.Undefined && D != null
			&& Moi.PlayerActor.TraitOrDefault<OrdresDiplomatie>() != null;

		IEnumerable<Player> Joueurs => Utilisable ? D.Autres(Moi) : Enumerable.Empty<Player>();

		int Recues => Utilisable ? D.Propositions.Count(p => p.A == Moi) : 0;

		[ObjectCreator.UseCtor]
		public DiplomatieLogic(Widget widget, World world)
		{
			this.world = world;

			var bouton = widget.Get<ButtonWidget>("DIPLOMATIE_BOUTON");
			panneau = widget.Get("DIPLOMATIE_PANNEAU");
			lignes = panneau.Get("LIGNES");
			modele = lignes.Get("LIGNE_MODELE");
			lignes.RemoveChild(modele);
			bas = panneau.Get("BAS");
			lignesY = lignes.Bounds.Y;
			panneauBas = panneau.Bounds.Height - bas.Bounds.Y;

			widget.IsVisible = () => Utilisable;
			bouton.IsDisabled = () => !Joueurs.Any();
			bouton.IsHighlighted = () => ouvert;
			bouton.GetTooltipDesc = () => Recues > 0
				? "Une proposition vous attend !"
				: "Cessez-le-feu avec un ennemi, vente d'énergie\nà un allié ou à un ennemi en trêve.";
			bouton.OnClick = () =>
			{
				ouvert = !ouvert;
				if (ouvert)
					Reconstruire();
			};

			var icone = bouton.GetOrNull<ImageWidget>("ICONE");
			if (icone != null)
				icone.GetImageName = () => bouton.IsDisabled() ? "diplomatie-disabled"
					: Recues > 0 && world.WorldTick / 12 % 2 == 0 ? "diplomatie-alerte" : "diplomatie";

			panneau.IsVisible = () => ouvert && Utilisable;

			var info = panneau.GetOrNull<LabelWidget>("INFO");
			if (info != null)
				info.GetText = () =>
				{
					var pm = Moi?.PlayerActor.TraitOrDefault<PowerManager>();
					var surplus = pm != null ? pm.ExcessPower : 0;
					var reputation = Moi != null && D != null ? D.Reputation(Moi) : 100;
					return $"Vous : {Diplomatie.NomReputation(reputation)} ({reputation}/100). 10 MW coûtent {D?.Info.Prix ?? 11} $/min, surplus : {surplus} MW. Caution de trêve : {D?.Info.Caution ?? 3000} $.";
				};

			var fermer = bas.GetOrNull<ButtonWidget>("FERMER");
			if (fermer != null)
				fermer.OnClick = () => ouvert = false;
		}

		public override void Tick()
		{
			// Nouvelle proposition reçue : le panneau s'ouvre.
			var recues = Recues;
			if (recues > recuesAvant && !ouvert)
			{
				ouvert = true;
				Reconstruire();
			}

			recuesAvant = recues;

			if (ouvert && !affiches.SequenceEqual(Joueurs))
				Reconstruire();
		}

		void Ordre(Player autre, string action, int valeur = 0)
		{
			world.IssueOrder(Diplomatie.Ordre(Moi, autre, action, valeur));
		}

		int Brouillon(Player p) { return brouillons.TryGetValue(p, out var v) ? v : 50; }

		void Reconstruire()
		{
			affiches = Joueurs.ToList();
			lignes.RemoveChildren();
			var y = 0;
			foreach (var p in affiches)
			{
				var ligne = modele.Clone();
				ligne.Bounds = new Rectangle(ligne.Bounds.X, y, ligne.Bounds.Width, ligne.Bounds.Height);
				Remplir(ligne, p);
				lignes.AddChild(ligne);
				y += ligne.Bounds.Height + Espacement;
			}

			var hauteur = Math.Max(0, y - Espacement);
			lignes.Bounds = new Rectangle(lignes.Bounds.X, lignesY, lignes.Bounds.Width, hauteur);
			bas.Bounds = new Rectangle(bas.Bounds.X, lignesY + hauteur + 6, bas.Bounds.Width, bas.Bounds.Height);
			panneau.Bounds = new Rectangle(panneau.Bounds.X, panneau.Bounds.Y, panneau.Bounds.Width, bas.Bounds.Y + panneauBas);
		}

		// Un bouton décrit par (texte, action) ; texte null : bouton caché.
		static void Bouton(Widget ligne, string nom, Func<(string Texte, Action Clic)> etat)
		{
			var b = ligne.Get<ButtonWidget>(nom);
			b.IsVisible = () => etat().Texte != null;
			b.GetText = () => etat().Texte ?? "";
			b.OnClick = () => etat().Clic?.Invoke();
		}

		void Remplir(Widget ligne, Player p)
		{
			var nom = ligne.Get<LabelWidget>("NOM");
			nom.GetText = () => p.PlayerName;
			nom.GetColor = () => p.Color;

			var reputation = ligne.Get<LabelWidget>("REPUTATION");
			reputation.GetText = () => $"{Diplomatie.NomReputation(D.Reputation(p))} ({D.Reputation(p)}/100)";
			reputation.GetColor = () => D.Reputation(p) > 75 ? Color.LightGreen : D.Reputation(p) > 25 ? Color.Orange : Color.Red;

			// --- Cessez-le-feu ---
			ligne.Get<LabelWidget>("ETAT").GetText = () => EtatTreve(p);
			Bouton(ligne, "B1", () => BoutonTreve(p, 0));
			Bouton(ligne, "B2", () => BoutonTreve(p, 1));
			Bouton(ligne, "B3", () => BoutonTreve(p, 2));

			// --- Énergie ---
			var energie = ligne.Get<LabelWidget>("ETAT_ENERGIE");
			energie.GetText = () => EtatEnergie(p);
			Bouton(ligne, "E1", () => BoutonEnergie(p, 0));
			Bouton(ligne, "E2", () => BoutonEnergie(p, 1));
			Bouton(ligne, "E3", () => BoutonEnergie(p, 2));
		}

		string EtatTreve(Player p)
		{
			if (D.Allies(Moi, p))
				return "Allié";

			var t = D.TreveEntre(Moi, p);
			if (t != null && t.Rupture < 0 && t.CasusBelli(Moi, D.Tick))
				return $"Casus belli ! Trêve : encore {Diplomatie.DureeRestante(t.Fin - D.Tick)}";

			if (t != null)
				return t.Rupture >= 0
					? $"Trêve rompue : guerre dans {Diplomatie.DureeRestante(t.Rupture - D.Tick)}"
					: $"Cessez-le-feu : encore {Diplomatie.DureeRestante(t.Fin - D.Tick)}";

			var recue = D.PropositionDe(p, Moi, TypeProposition.Treve);
			if (recue != null)
				return $"Vous propose {recue.Valeur} min de trêve";

			var envoyee = D.PropositionDe(Moi, p, TypeProposition.Treve);
			if (envoyee != null)
				return $"Trêve de {envoyee.Valeur} min proposée...";

			if (D.Ennemis(Moi, p) && !D.PeutPayerCaution(Moi))
				return $"En guerre — trêve : il faut {D.Info.Caution} $";

			return D.Ennemis(Moi, p) ? "En guerre — proposer une trêve :" : "Neutre";
		}

		(string, Action) BoutonTreve(Player p, int i)
		{
			if (D.Allies(Moi, p))
				return (null, null);

			var t = D.TreveEntre(Moi, p);
			if (t != null)
				return i == 0 && D.PeutRompre(t, Moi) ? (t.CasusBelli(Moi, D.Tick) ? "Riposter" : "Trahir", () => Ordre(p, "treve-rompre")) : (null, null);

			if (D.PropositionDe(p, Moi, TypeProposition.Treve) != null)
				return i == 0 ? ("Accepter", () => Ordre(p, "treve-accepter"))
					: i == 1 ? ("Refuser", () => Ordre(p, "treve-refuser")) : (null, null);

			if (D.PropositionDe(Moi, p, TypeProposition.Treve) != null)
				return i == 0 ? ("Annuler", () => Ordre(p, "treve-annuler")) : (null, null);

			if (!D.PeutProposerTreve(Moi, p) || !D.PeutPayerCaution(Moi) || i >= D.Info.Durees.Length)
				return (null, null);

			var minutes = D.Info.Durees[i];
			return ($"{minutes} min", () => Ordre(p, "treve-proposer", minutes));
		}

		string Prix(int mw) { return Diplomatie.FormatDollars(D.PrixParMinuteDixiemes(mw)); }

		string EtatEnergie(Player p)
		{
			if (!D.PeutCommercer(Moi, p))
				return D.Allies(Moi, p) ? "" : "Énergie : seulement pendant une trêve";

			var vente = D.ContratDe(Moi, p);
			var achat = D.ContratDe(p, Moi);
			if (vente != null || achat != null)
			{
				var c = vente ?? achat;
				var sens = vente != null ? $"Vend {c.MW} MW : +{Prix(c.MW)}/min" : $"Achète {c.MW} MW : -{Prix(c.MW)}/min";
				return c.Relie ? sens : sens + " (ligne coupée)";
			}

			var recue = D.PropositionDe(p, Moi, TypeProposition.Energie);
			if (recue != null)
				return $"Vous offre {recue.Valeur} MW pour {Prix(recue.Valeur)}/min";

			var envoyee = D.PropositionDe(Moi, p, TypeProposition.Energie);
			if (envoyee != null)
				return $"Offre envoyée : {envoyee.Valeur} MW...";

			var mw = Brouillon(p);
			return $"Vendre {mw} MW ({Prix(mw)}/min)";
		}

		(string, Action) BoutonEnergie(Player p, int i)
		{
			if (!D.PeutCommercer(Moi, p))
				return (null, null);

			if (D.ContratDe(Moi, p) != null || D.ContratDe(p, Moi) != null)
				return i == 0 ? ("Arrêter", () => Ordre(p, "energie-arreter")) : (null, null);

			if (D.PropositionDe(p, Moi, TypeProposition.Energie) != null)
				return i == 0 ? ("Accepter", () => Ordre(p, "energie-accepter"))
					: i == 1 ? ("Refuser", () => Ordre(p, "energie-refuser")) : (null, null);

			if (D.PropositionDe(Moi, p, TypeProposition.Energie) != null)
				return i == 0 ? ("Annuler", () => Ordre(p, "energie-annuler")) : (null, null);

			var pas = D.Info.PasEnergie;
			var mw = Brouillon(p);
			return i switch
			{
				0 => ($"-{pas}", () => brouillons[p] = Math.Max(pas, mw - pas)),
				1 => ($"+{pas}", () => brouillons[p] = Math.Min(D.Info.MaxEnergie, mw + pas)),
				_ => ("Proposer", () => Ordre(p, "energie-proposer", mw)),
			};
		}
	}
}
