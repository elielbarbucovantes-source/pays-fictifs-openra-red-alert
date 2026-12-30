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

namespace OpenRA.Mods.Fictifs.Succes
{
	/// <summary>Un record livré avec le jeu (mods/fictifs/records.yaml).</summary>
	public sealed class DefinitionRecord
	{
		public readonly string Id;
		public readonly string Titre;
		public readonly string Texte;
		public readonly string Unite;
		public readonly long Valeur;
		public readonly string Joueur;

		/// <summary>Valeur atteinte à 10, 20, 30... minutes pendant la partie du record.</summary>
		public readonly long[] Paliers;

		public DefinitionRecord(MiniYamlNode noeud)
		{
			var d = noeud.Value.ToDictionary(y => y.Value);
			string Champ(string nom) => d.TryGetValue(nom, out var v) ? v ?? "" : "";

			Id = noeud.Key;
			Titre = Champ("Titre");
			Texte = Champ("Texte");
			Unite = Champ("Unite");
			Joueur = Champ("Joueur");
			Valeur = long.Parse(Champ("Valeur"), NumberStyles.Integer, CultureInfo.InvariantCulture);
			Paliers = Champ("Paliers").Split(',', StringSplitOptions.RemoveEmptyEntries)
				.Select(p => long.Parse(p.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture)).ToArray();
		}
	}

	public sealed class RecordJoueur
	{
		public long Valeur { get; set; }
		public string Joueur { get; set; }
		public string Carte { get; set; }
		public DateTime Date { get; set; }
	}

	public sealed class DonneesRecords
	{
		/// <summary>Records du jeu battus dans une partie jouée sur ce PC, par n'importe quel joueur humain.</summary>
		public Dictionary<string, RecordJoueur> Battus { get; set; } = new();

		/// <summary>Meilleures valeurs du joueur de ce PC.</summary>
		public Dictionary<string, RecordJoueur> Perso { get; set; } = new();
	}

	/// <summary>
	/// Records : ceux livrés avec le jeu, et ceux battus depuis (SupportDir/fictifs-records.json).
	/// Purement local, comme les succès : rien ne passe par le réseau.
	/// </summary>
	public static class StockRecords
	{
		public const string Catalogue = "fictifs|records.yaml";
		const string NomFichier = "fictifs-records.json";

		static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
		static readonly NumberFormatInfo Milliers = new() { NumberGroupSeparator = " ", NumberDecimalDigits = 0 };
		static List<DefinitionRecord> tous;
		static DonneesRecords donnees;

		static string Chemin => Path.Combine(Platform.SupportDir, NomFichier);

		public static IReadOnlyList<DefinitionRecord> Tous
		{
			get
			{
				if (tous != null)
					return tous;

				try
				{
					using var flux = Game.ModData.DefaultFileSystem.Open(Catalogue);
					tous = MiniYaml.FromStream(flux, Catalogue).Select(n => new DefinitionRecord(n)).ToList();
				}
				catch (Exception e)
				{
					Log.Write("debug", $"Records illisibles : {e}");
					tous = new List<DefinitionRecord>();
				}

				return tous;
			}
		}

		static DonneesRecords Donnees
		{
			get
			{
				if (donnees != null)
					return donnees;

				try
				{
					if (File.Exists(Chemin))
						donnees = JsonSerializer.Deserialize<DonneesRecords>(File.ReadAllText(Chemin));
				}
				catch (Exception e)
				{
					Log.Write("debug", $"Records : {Chemin} illisible : {e.Message}");
					try
					{
						File.Copy(Chemin, Chemin + ".illisible", true);
					}
					catch (Exception)
					{
						// Tant pis : on repart de zéro.
					}
				}

				return donnees ??= new DonneesRecords();
			}
		}

		/// <summary>Record battu sur ce PC, ou null si celui du jeu tient toujours.</summary>
		public static RecordJoueur Battu(DefinitionRecord r)
		{
			return Donnees.Battus.TryGetValue(r.Id, out var b) && b.Valeur > r.Valeur ? b : null;
		}

		public static RecordJoueur Perso(DefinitionRecord r) { return Donnees.Perso.TryGetValue(r.Id, out var p) ? p : null; }

		public static (long Valeur, string Joueur) ABattre(DefinitionRecord r)
		{
			var b = Battu(r);
			return b != null ? (b.Valeur, b.Joueur) : (r.Valeur, r.Joueur);
		}

		/// <summary>Note la valeur finale d'un joueur ; vrai si elle bat le record.</summary>
		public static bool Noter(DefinitionRecord r, long valeur, string joueur, string carte, bool local)
		{
			if (valeur <= 0)
				return false;

			var essai = new RecordJoueur { Valeur = valeur, Joueur = joueur, Carte = carte, Date = DateTime.Now };
			var perso = Perso(r);
			if (local && (perso == null || valeur > perso.Valeur))
				Donnees.Perso[r.Id] = essai;

			if (valeur <= ABattre(r).Valeur)
				return false;

			Donnees.Battus[r.Id] = essai;
			return true;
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
				Log.Write("debug", $"Records : sauvegarde impossible : {e.Message}");
			}
		}

		public static string Texte(DefinitionRecord r, long valeur)
		{
			return valeur.ToString("N", Milliers) + (r.Unite.Length > 0 ? " " + r.Unite : "");
		}
	}
}
