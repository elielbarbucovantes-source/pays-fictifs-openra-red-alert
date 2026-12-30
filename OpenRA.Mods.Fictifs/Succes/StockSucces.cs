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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenRA.FileSystem;
using OpenRA.Mods.Fictifs.Widgets;

namespace OpenRA.Mods.Fictifs.Succes
{
	/// <summary>Une condition « compteur &gt;= valeur » (voir la liste des compteurs dans mods/fictifs/succes.yaml).</summary>
	public sealed class ClauseSucces
	{
		static readonly string[] Operateurs = { ">=", "<=", "=" };

		public readonly string Compteur;
		public readonly string Operateur;
		public readonly long Valeur;

		ClauseSucces(string compteur, string operateur, long valeur)
		{
			Compteur = compteur;
			Operateur = operateur;
			Valeur = valeur;
		}

		public static ClauseSucces Lire(string texte)
		{
			foreach (var op in Operateurs)
			{
				var i = texte.IndexOf(op, StringComparison.Ordinal);
				if (i > 0)
					return new ClauseSucces(texte[..i].Trim(), op,
						long.Parse(texte[(i + op.Length)..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture));
			}

			throw new InvalidDataException($"Condition de succès illisible : « {texte} »");
		}

		public static ClauseSucces[] LireListe(string texte)
		{
			return string.IsNullOrWhiteSpace(texte)
				? Array.Empty<ClauseSucces>()
				: texte.Split(',').Select(c => Lire(c.Trim())).ToArray();
		}

		public bool Vraie(long v)
		{
			return Operateur == ">=" ? v >= Valeur : Operateur == "<=" ? v <= Valeur : v == Valeur;
		}
	}

	public sealed class DefinitionSucces
	{
		public readonly string Id;
		public readonly string Titre;
		public readonly string Texte;
		public readonly string Objectif;
		public readonly string Categorie;
		public readonly bool Secret;

		/// <summary>Pseudos à qui ce succès est offert, sans remplir les conditions.</summary>
		public readonly string[] Offert;

		/// <summary>Son joué en boucle pendant DureeSon secondes après l'obtention (vide : aucun).</summary>
		public readonly string Son;
		public readonly int DureeSon;

		/// <summary>Conditions à réunir dans une même partie.</summary>
		public readonly ClauseSucces[] Partie;

		/// <summary>Conditions sur le total de toutes les parties.</summary>
		public readonly ClauseSucces[] Carriere;

		public DefinitionSucces(MiniYamlNode noeud, string categorie)
		{
			var d = noeud.Value.ToDictionary(y => y.Value);
			string Champ(string nom) => d.TryGetValue(nom, out var v) ? v ?? "" : "";

			Id = noeud.Key;
			Categorie = categorie;
			Titre = Champ("Titre");
			Texte = Champ("Texte");
			Objectif = Champ("Objectif");
			Secret = Champ("Secret") == "True";
			Offert = Champ("Offert").Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToArray();
			Son = Champ("Son");
			DureeSon = Son.Length > 0 ? int.Parse(Champ("DureeSon"), NumberStyles.Integer, CultureInfo.InvariantCulture) : 0;
			Partie = ClauseSucces.LireListe(Champ("Partie"));
			Carriere = ClauseSucces.LireListe(Champ("Carriere"));
			if (Partie.Length + Carriere.Length == 0)
				throw new InvalidDataException($"Succès {Id} : ni Partie ni Carriere.");
		}
	}

	public static class CatalogueSucces
	{
		public const string Fichier = "fictifs|succes.yaml";

		static List<DefinitionSucces> tous;

		public static IReadOnlyList<DefinitionSucces> Tous
		{
			get
			{
				if (tous == null)
				{
					try
					{
						tous = Charger(Game.ModData.DefaultFileSystem);
					}
					catch (Exception e)
					{
						Log.Write("debug", $"Succès illisibles : {e}");
						tous = new List<DefinitionSucces>();
					}
				}

				return tous;
			}
		}

		public static List<DefinitionSucces> Charger(IReadOnlyFileSystem fs)
		{
			using var flux = fs.Open(Fichier);
			return MiniYaml.FromStream(flux, Fichier)
				.SelectMany(c => c.Value.Nodes.Select(n => new DefinitionSucces(n, c.Key)))
				.ToList();
		}
	}

	/// <summary>Bandeau affiché en partie : succès débloqué ou titre décerné.</summary>
	public record Annonce(string Entete, string Titre, string Texte);

	public sealed class PartieSucces
	{
		public string Id { get; set; }
		public Dictionary<string, long> Compteurs { get; set; } = new();
	}

	public sealed class DonneesSucces
	{
		/// <summary>Total des parties anciennes ; les récentes sont gardées à part.</summary>
		public Dictionary<string, long> Total { get; set; } = new();
		public List<PartieSucces> Recentes { get; set; } = new();
		public Dictionary<string, DateTime> Debloques { get; set; } = new();
		public List<string> NonVus { get; set; } = new();

		/// <summary>Citations de chroniques.txt déjà affichées (écran de chargement ou salon).</summary>
		public HashSet<string> CitationsVues { get; set; } = new();
	}

	/// <summary>
	/// Progression du joueur de ce PC (SupportDir/fictifs-succes.json). Purement local : rien ne
	/// passe par le réseau. Chaque partie garde ses propres compteurs, remplacés et non ajoutés :
	/// une partie sauvegardée puis rechargée (le moteur la rejoue depuis le début) ne compte qu'une fois.
	/// </summary>
	public static class StockSucces
	{
		const string NomFichier = "fictifs-succes.json";
		const int MaxRecentes = 60;

		static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
		static DonneesSucces donnees;

		/// <summary>Succès et titres à annoncer à l'écran.</summary>
		public static readonly Queue<Annonce> Annonces = new();

		static string Chemin => Path.Combine(Platform.SupportDir, NomFichier);

		static DonneesSucces Donnees
		{
			get
			{
				if (donnees != null)
					return donnees;

				try
				{
					if (File.Exists(Chemin))
						donnees = JsonSerializer.Deserialize<DonneesSucces>(File.ReadAllText(Chemin));
				}
				catch (Exception e)
				{
					Log.Write("debug", $"Succès : {Chemin} illisible : {e.Message}");
					try
					{
						File.Copy(Chemin, Chemin + ".illisible", true);
					}
					catch (Exception)
					{
						// Tant pis : on repart de zéro.
					}
				}

				return donnees ??= new DonneesSucces();
			}
		}

		public static bool Debloque(string id) { return Donnees.Debloques.ContainsKey(id); }

		public static DateTime? Date(string id) { return Donnees.Debloques.TryGetValue(id, out var d) ? d : null; }

		public static int NonVus => Donnees.NonVus.Count;

		public static bool EstNouveau(string id) { return Donnees.NonVus.Contains(id); }

		public static void ToutVu()
		{
			if (Donnees.NonVus.Count == 0)
				return;

			Donnees.NonVus.Clear();
			Sauver();
		}

		const string CompteurCitations = "citations";
		static HashSet<string> citations;

		/// <summary>
		/// Note une citation affichée ; vrai si c'est la première fois. Appelé dès l'écran de chargement,
		/// avant que Game.ModData soit prêt : ne pas toucher ici au catalogue des succès.
		/// </summary>
		public static bool NoterCitation(string citation)
		{
			if (!Donnees.CitationsVues.Add(citation))
				return false;

			Sauver();
			return true;
		}

		/// <summary>Débloque les succès de lecture, qui se gagnent hors partie (menu principal, salon).</summary>
		public static void VerifierCitations()
		{
			foreach (var s in CatalogueSucces.Tous)
				if (s.Partie.Length == 0 && s.Carriere.All(c => c.Compteur == CompteurCitations && c.Vraie(Carriere(c.Compteur))))
					Debloquer(s);
		}

		/// <summary>Débloque les succès offerts au pseudo de ce PC (champ Offert de succes.yaml).</summary>
		public static void VerifierOfferts()
		{
			var pseudo = Game.Settings.Player.Name?.Trim();
			foreach (var s in CatalogueSucces.Tous)
				if (s.Offert.Contains(pseudo, StringComparer.OrdinalIgnoreCase))
					Debloquer(s);
		}

		public static long Carriere(string compteur)
		{
			// Seules comptent les citations encore présentes dans le fichier.
			if (compteur == CompteurCitations)
			{
				citations ??= Chroniques.Charger(Game.ModData.DefaultFileSystem, Chroniques.Fichier).Select(c => c.Citation).ToHashSet();
				return citations.Count(Donnees.CitationsVues.Contains);
			}

			Donnees.Total.TryGetValue(compteur, out var v);
			foreach (var p in Donnees.Recentes)
				if (p.Compteurs.TryGetValue(compteur, out var n))
					v += n;

			return v;
		}

		public static void Debloquer(DefinitionSucces s)
		{
			if (Debloque(s.Id))
				return;

			Donnees.Debloques[s.Id] = DateTime.Now;
			Donnees.NonVus.Add(s.Id);
			Annonces.Enqueue(new Annonce("Succès débloqué", s.Titre, s.Texte));
			Sauver();
		}

		/// <summary>Copie de ce qui est déjà noté pour une partie (null si rien) : utile si elle est rechargée.</summary>
		public static Dictionary<string, long> CompteursPartie(string idPartie)
		{
			var partie = Donnees.Recentes.FirstOrDefault(p => p.Id == idPartie);
			return partie == null ? null : new Dictionary<string, long>(partie.Compteurs);
		}

		/// <summary>Remet une partie dans l'état donné, ou l'oublie si null (menu debug utilisé).</summary>
		public static void RetablirPartie(string idPartie, Dictionary<string, long> compteurs)
		{
			var partie = Donnees.Recentes.FirstOrDefault(p => p.Id == idPartie);
			if (partie == null)
				return;

			if (compteurs == null)
				Donnees.Recentes.Remove(partie);
			else
				partie.Compteurs = new Dictionary<string, long>(compteurs);

			Sauver();
		}

		/// <summary>Met à jour les compteurs de la partie en cours (jamais à la baisse).</summary>
		public static void NoterPartie(string idPartie, IEnumerable<KeyValuePair<string, long>> compteurs)
		{
			var partie = Donnees.Recentes.FirstOrDefault(p => p.Id == idPartie);
			foreach (var c in compteurs)
			{
				if (c.Value <= 0)
					continue;

				if (partie == null)
				{
					partie = new PartieSucces { Id = idPartie };
					Donnees.Recentes.Add(partie);
				}

				partie.Compteurs.TryGetValue(c.Key, out var avant);
				partie.Compteurs[c.Key] = Math.Max(avant, c.Value);
			}

			while (Donnees.Recentes.Count > MaxRecentes)
			{
				foreach (var c in Donnees.Recentes[0].Compteurs)
				{
					Donnees.Total.TryGetValue(c.Key, out var v);
					Donnees.Total[c.Key] = v + c.Value;
				}

				Donnees.Recentes.RemoveAt(0);
			}
		}

		public static void Sauver()
		{
			try
			{
				var temporaire = Chemin + ".tmp";
				File.WriteAllText(temporaire, JsonSerializer.Serialize(Donnees, Options));
				File.Move(temporaire, Chemin, true);
			}
			catch (Exception e)
			{
				Log.Write("debug", $"Succès : sauvegarde impossible : {e.Message}");
			}
		}

		/// <summary>Avancement de 0 à 1 et texte « 12 / 155 » (null si le succès n'a rien à compter).</summary>
		public static (float Part, string Texte) Avancement(DefinitionSucces s)
		{
			if (Debloque(s.Id))
				return (1, null);

			var clauses = s.Carriere.Where(c => c.Operateur == ">=").ToArray();
			if (clauses.Length == 0)
				return (0, null);

			if (clauses.Length == 1)
			{
				var v = Math.Min(Carriere(clauses[0].Compteur), clauses[0].Valeur);
				return ((float)v / clauses[0].Valeur, $"{v} / {clauses[0].Valeur}");
			}

			var faites = clauses.Count(c => c.Vraie(Carriere(c.Compteur)));
			return ((float)faites / clauses.Length, $"{faites} / {clauses.Length}");
		}
	}
}
