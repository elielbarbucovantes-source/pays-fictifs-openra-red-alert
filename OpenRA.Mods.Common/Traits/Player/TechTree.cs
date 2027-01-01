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
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	[TraitLocation(SystemActors.Player)]
	[Desc("Manages build limits and pre-requisites.", " Attach this to the player actor.")]
	public class TechTreeInfo : TraitInfo
	{
		public override object Create(ActorInitializer init) { return new TechTree(init); }
	}

	public class TechTree
	{
		readonly List<Watcher> watchers = new();

		// PERF: Creating or removing a building triggers one update for each prerequisite it provides, and most of
		// them change nothing. The watchers only depend on the prerequisites, so they can be skipped in this case.
		Dictionary<string, int> watchedPrerequisites;
		int updateDepth;
		bool nestedUpdate;

		public TechTree(ActorInitializer init)
		{
			Owner = init.Self.Owner;
			init.World.ActorAdded += ActorChanged;
			init.World.ActorRemoved += ActorChanged;
		}

		public void ActorChanged(Actor a)
		{
			var bi = a.Info.TraitInfoOrDefault<BuildableInfo>();
			if (a.Owner == Owner && (a.Info.HasTraitInfo<ITechTreePrerequisiteInfo>() || (bi != null && bi.BuildLimit > 0)))
				Update();
		}

		public void Update()
		{
			var ownedPrerequisites = GatherOwnedPrerequisites(Owner);

			// A watcher may trigger another update. The watchers have then not all seen the same state,
			// so an update is only skipped or remembered when it is not nested and has no nested update.
			if (updateDepth > 0)
				nestedUpdate = true;
			else if (watchedPrerequisites != null && SamePrerequisites(watchedPrerequisites, ownedPrerequisites))
				return;
			else
				nestedUpdate = false;

			watchedPrerequisites = null;
			updateDepth++;
			try
			{
				foreach (var w in watchers)
					w.Update(ownedPrerequisites);
			}
			finally
			{
				updateDepth--;
			}

			if (updateDepth == 0 && !nestedUpdate)
				watchedPrerequisites = ownedPrerequisites;
		}

		static bool SamePrerequisites(Dictionary<string, int> a, Dictionary<string, int> b)
		{
			if (a.Count != b.Count)
				return false;

			foreach (var (name, count) in a)
				if (!b.TryGetValue(name, out var otherCount) || otherCount != count)
					return false;

			return true;
		}

		public void Add(string key, string[] prerequisites, int limit, ITechTreeElement tte)
		{
			watchedPrerequisites = null;
			watchers.Add(new Watcher(key, prerequisites, limit, tte));
		}

		public void Remove(string key)
		{
			watchers.RemoveAll(x => x.Key == key);
		}

		public void Remove(ITechTreeElement tte)
		{
			watchers.RemoveAll(x => x.RegisteredBy == tte);
		}

		public bool HasPrerequisites(IEnumerable<string> prerequisites)
		{
			var prerequisitesList = prerequisites as ICollection<string> ?? prerequisites.ToList();
			var limited = LimitedBuildables(Owner);
			var needsBuildables = limited.Count > 0 && prerequisitesList.Any(p => limited.Contains(p.Replace("!", "").Replace("~", "")));
			var ownedPrereqs = GatherOwnedPrerequisites(Owner, needsBuildables);
			return prerequisitesList.All(p => !(p.Replace("~", "").StartsWith("!", StringComparison.Ordinal)
					^ !ownedPrereqs.ContainsKey(p.Replace("!", "").Replace("~", ""))));
		}

		HashSet<string> limitedBuildables;

		// PERF: Names of the actors that have a build limit. Only a few of them do, and the rules don't change during a game.
		HashSet<string> LimitedBuildables(Player player)
		{
			return limitedBuildables ??= player == null ? new HashSet<string>() : player.World.Map.Rules.Actors.Values
				.Where(a => a.TraitInfoOrDefault<BuildableInfo>()?.BuildLimit > 0)
				.Select(a => a.Name)
				.ToHashSet();
		}

		Dictionary<string, int> GatherOwnedPrerequisites(Player player, bool includeBuildables = true)
		{
			var ret = new Dictionary<string, int>();
			if (player == null)
				return ret;

			// Add all actors that provide prerequisites
			// PERF: Avoid LINQ.
			foreach (var b in player.World.ActorsWithTrait<ITechTreePrerequisite>())
			{
				if (b.Actor.Owner != player || !b.Actor.IsInWorld || b.Actor.IsDead)
					continue;

				foreach (var p in b.Trait.ProvidesPrerequisites)
				{
					// Ignore bogus prerequisites
					if (p == null)
						continue;

					ret.TryGetValue(p, out var count);
					ret[p] = count + 1;
				}
			}

			var limited = LimitedBuildables(player);
			if (!includeBuildables || limited.Count == 0)
				return ret;

			// Add buildables that have a build limit set and are not already in the list
			var buildables = player.World.ActorsWithTrait<Buildable>()
				.Where(a =>
					a.Actor.Owner == player &&
					a.Actor.IsInWorld &&
					!a.Actor.IsDead &&
					limited.Contains(a.Actor.Info.Name) &&
					!ret.ContainsKey(a.Actor.Info.Name));

			foreach (var buildable in buildables)
			{
				var name = buildable.Actor.Info.Name;
				ret.TryGetValue(name, out var count);
				ret[name] = count + 1;
			}

			return ret;
		}

		public Player Owner { get; }

		sealed class Watcher
		{
			public readonly string Key;
			public ITechTreeElement RegisteredBy { get; }

			// Strings may be either actor type, or "alternate name" key
			// PERF: The annotations are parsed only once.
			readonly (string Name, bool Inverted, bool Hides)[] prerequisites;
			bool hasPrerequisites;
			readonly int limit;
			bool hidden;
			bool initialized = false;

			public Watcher(string key, string[] prerequisites, int limit, ITechTreeElement watcher)
			{
				Key = key;
				this.prerequisites = prerequisites.Select(p =>
				{
					var withoutTilde = p.Replace("~", "");
					return (
						withoutTilde.Replace("!", ""),
						withoutTilde.StartsWith("!", StringComparison.Ordinal),
						p.StartsWith("~", StringComparison.Ordinal));
				}).ToArray();
				RegisteredBy = watcher;
				hasPrerequisites = false;
				this.limit = limit;
				hidden = false;
			}

			bool HasPrerequisites(Dictionary<string, int> ownedPrerequisites)
			{
				// PERF: Avoid LINQ.
				foreach (var (name, inverted, _) in prerequisites)
					if (inverted ^ !ownedPrerequisites.ContainsKey(name))
						return false;

				return true;
			}

			bool IsHidden(Dictionary<string, int> ownedPrerequisites)
			{
				// PERF: Avoid LINQ.
				foreach (var (name, inverted, hides) in prerequisites)
					if (hides && (inverted ^ !ownedPrerequisites.ContainsKey(name)))
						return true;

				return false;
			}

			public void Update(Dictionary<string, int> ownedPrerequisites)
			{
				var hasReachedLimit = limit > 0 && ownedPrerequisites.TryGetValue(Key, out var count) && count >= limit;

				// The '!' annotation inverts prerequisites: "I'm buildable if this prerequisite *isn't* met"
				var nowHasPrerequisites = !hasReachedLimit && HasPrerequisites(ownedPrerequisites);
				var nowHidden = IsHidden(ownedPrerequisites);

				if (initialized == false)
				{
					initialized = true;
					hasPrerequisites = !nowHasPrerequisites;
					hidden = !nowHidden;
				}

				// Hide the item from the UI if a prereq annotated with '~' is not met.
				if (nowHidden && !hidden)
					RegisteredBy.PrerequisitesItemHidden(Key);

				if (!nowHidden && hidden)
					RegisteredBy.PrerequisitesItemVisible(Key);

				if (nowHasPrerequisites && !hasPrerequisites)
					RegisteredBy.PrerequisitesAvailable(Key);

				if (!nowHasPrerequisites && hasPrerequisites)
					RegisteredBy.PrerequisitesUnavailable(Key);

				hidden = nowHidden;
				hasPrerequisites = nowHasPrerequisites;
			}
		}
	}
}
