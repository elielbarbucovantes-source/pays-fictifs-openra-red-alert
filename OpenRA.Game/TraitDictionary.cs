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
using System.Runtime.InteropServices;
using OpenRA.Primitives;
using OpenRA.Support;
using OpenRA.Traits;

namespace OpenRA
{
	static class ListExts
	{
		public static int BinarySearchMany(this List<Actor> list, uint searchFor)
		{
			var start = 0;
			var end = list.Count;
			while (start != end)
			{
				var mid = (start + end) / 2;
				if (list[mid].ActorID < searchFor)
					start = mid + 1;
				else
					end = mid;
			}

			return start;
		}

		public static int BinarySearchMany(this List<uint> list, uint searchFor)
		{
			var span = CollectionsMarshal.AsSpan(list);
			var start = 0;
			var end = span.Length;
			while (start != end)
			{
				var mid = (int)((uint)(start + end) / 2);
				if (span[mid] < searchFor)
					start = mid + 1;
				else
					end = mid;
			}

			return start;
		}
	}

	/// <summary>
	/// Provides efficient ways to query a set of actors by their traits.
	/// </summary>
	sealed class TraitDictionary
	{
		static readonly Func<Type, ITraitContainer> CreateTraitContainer = t =>
			(ITraitContainer)typeof(TraitContainer<>).MakeGenericType(t).GetConstructor(Type.EmptyTypes).Invoke(null);

		readonly Dictionary<Type, ITraitContainer> traits = new();

		// PERF: Most of the interfaces and base types of the traits are never queried. Keeping a sorted container for
		// each of them makes the creation and the removal of an actor very slow when there are thousands of actors.
		// A container is therefore only created, and filled with the existing traits, when it is queried for the first time.
		readonly Dictionary<uint, (Actor Actor, List<object> Traits)> traitsByActor = new();

		// The existing containers that hold the traits of a given type.
		readonly Dictionary<Type, ITraitContainer[]> containersByTraitType = new();

		readonly List<ITraitContainer> containersToCompact = new();

		// The interfaces and base types of each type of trait.
		readonly Dictionary<Type, HashSet<Type>> heldTypes = new();

		ITraitContainer InnerGet(Type t)
		{
			if (traits.TryGetValue(t, out var container))
				return container;

			container = CreateTraitContainer(t);
			traits.Add(t, container);

			var matchingTypes = new HashSet<Type>();
			foreach (var traitType in containersByTraitType.Keys)
				if (heldTypes[traitType].Contains(t))
					matchingTypes.Add(traitType);

			foreach (var traitType in matchingTypes)
				containersByTraitType[traitType] = containersByTraitType[traitType].Append(container).ToArray();

			if (matchingTypes.Count > 0)
				foreach (var (_, (actor, actorTraits)) in traitsByActor.OrderBy(a => a.Key))
					foreach (var trait in actorTraits)
						if (matchingTypes.Contains(trait.GetType()))
							container.Add(actor, trait);

			return container;
		}

		TraitContainer<T> InnerGet<T>()
		{
			return (TraitContainer<T>)InnerGet(typeof(T));
		}

		public void PrintReport()
		{
			Log.AddChannel("traitreport", "traitreport.log");
			foreach (var t in traits.OrderByDescending(t => t.Value.Queries).TakeWhile(t => t.Value.Queries > 0))
				Log.Write("traitreport", $"{t.Key.Name}: {t.Value.Queries}");
		}

		public void AddTrait(Actor actor, object val)
		{
			if (!traitsByActor.TryGetValue(actor.ActorID, out var actorTraits))
				traitsByActor.Add(actor.ActorID, actorTraits = (actor, new List<object>()));

			actorTraits.Traits.Add(val);

			var type = val.GetType();
			if (!containersByTraitType.TryGetValue(type, out var containers))
			{
				var held = type.GetInterfaces().Concat(type.BaseTypes()).ToHashSet();
				heldTypes.Add(type, held);
				containers = held.Where(traits.ContainsKey).Select(t => traits[t]).ToArray();
				containersByTraitType.Add(type, containers);
			}

			foreach (var container in containers)
				container.Add(actor, val);
		}

		static void CheckDestroyed(Actor actor)
		{
			if (actor.Disposed)
				throw new InvalidOperationException($"Attempted to get trait from destroyed object ({actor})");
		}

		public T Get<T>(Actor actor)
		{
			CheckDestroyed(actor);
			return InnerGet<T>().Get(actor);
		}

		public T GetOrDefault<T>(Actor actor)
		{
			CheckDestroyed(actor);
			return InnerGet<T>().GetOrDefault(actor);
		}

		public IEnumerable<T> WithInterface<T>(Actor actor)
		{
			CheckDestroyed(actor);
			return InnerGet<T>().GetMultiple(actor.ActorID);
		}

		public IEnumerable<TraitPair<T>> ActorsWithTrait<T>()
		{
			return InnerGet<T>().All();
		}

		/// <summary>PERF: Same as ActorsHavingTrait for ISync, without looking at each trait.</summary>
		internal IEnumerable<Actor> SyncedActors()
		{
			return InnerGet<ISync>().SyncedActors();
		}

		public IEnumerable<Actor> ActorsHavingTrait<T>()
		{
			return InnerGet<T>().Actors();
		}

		public IEnumerable<Actor> ActorsHavingTrait<T>(Func<T, bool> predicate)
		{
			return InnerGet<T>().Actors(predicate);
		}

		public void RemoveActor(Actor a)
		{
			// PERF: Only look at the containers of the traits that this actor has, instead of all the existing ones.
			if (!traitsByActor.Remove(a.ActorID, out var actorTraits))
				return;

			foreach (var trait in actorTraits.Traits)
				foreach (var container in containersByTraitType[trait.GetType()])
					if (container.RemoveActor(a.ActorID))
						containersToCompact.Add(container);
		}

		/// <summary>
		/// Reclaims the space left by the removed actors, when there is enough of it.
		/// Must not be called while enumerating actors or traits.
		/// </summary>
		public void Compact()
		{
			foreach (var container in containersToCompact)
				container.Compact();

			containersToCompact.Clear();
		}

		public void ApplyToActorsWithTrait<T>(Action<Actor, T> action)
		{
			InnerGet<T>().ApplyToAll(action);
		}

		public void ApplyToActorsWithTraitTimed<T>(Action<Actor, T> action, string text)
		{
			InnerGet<T>().ApplyToAllTimed(action, text);
		}

		/// <summary>Ticks every trait that is not asleep, in the usual order.</summary>
		public void TickAll()
		{
			InnerGet<ITick>().TickAwake();
		}

		/// <summary>Makes sure that a sleeping trait is ticked again.</summary>
		public void WakeTick(Actor actor, ITick trait)
		{
			InnerGet<ITick>().Wake(actor, trait);
		}

		interface ITraitContainer
		{
			void Add(Actor actor, object trait);

			/// <summary>Returns true the first time that the container should be compacted.</summary>
			bool RemoveActor(uint actor);
			void Compact();

			int Queries { get; }
		}

		sealed class TraitContainer<T> : ITraitContainer
		{
			readonly List<Actor> actors = new();
			readonly List<T> traits = new();

			// PERF: The IDs of the actors, so that a search doesn't have to load each actor from memory.
			readonly List<uint> actorIDs = new();
			uint? lastRemovedActor;

			// PERF: Moving the end of these lists for each removed actor is slow when there are thousands of actors.
			// Removed entries keep their ID (so the searches still work) but their actor is null: they must be skipped.
			int removed;
			bool compactRequested;

			// PERF: Only the ITick container has states: one byte per trait, so that the sleeping ones
			// can be skipped by the vectorized search of Span without touching the traits themselves.
			const byte Asleep = 0;
			const byte AlwaysAwake = 1;
			const byte Awake = 2;
			readonly List<byte> states = typeof(T) == typeof(ITick) ? new List<byte>() : null;

			public int Queries { get; private set; }

			public void Add(Actor actor, object trait)
			{
				var insertIndex = actorIDs.BinarySearchMany(actor.ActorID + 1);
				actors.Insert(insertIndex, actor);
				actorIDs.Insert(insertIndex, actor.ActorID);
				lastRemovedActor = null;
				traits.Insert(insertIndex, (T)trait);
				states?.Insert(insertIndex, trait is ISleepingTick ? Awake : AlwaysAwake);
			}

			public T Get(Actor actor)
			{
				var result = GetOrDefault(actor);
				if (result == null)
					throw new InvalidOperationException($"Actor {actor.Info.Name} does not have trait of type `{typeof(T)}`");

				return result;
			}

			public T GetOrDefault(Actor actor)
			{
				++Queries;
				var index = actorIDs.BinarySearchMany(actor.ActorID);
				if (index >= actors.Count || actors[index] != actor)
					return default;

				if (index + 1 < actors.Count && actors[index + 1] == actor)
					throw new InvalidOperationException($"Actor {actor.Info.Name} has multiple traits of type `{typeof(T)}`");

				return traits[index];
			}

			public IEnumerable<T> GetMultiple(uint actor)
			{
				// PERF: Custom enumerator for efficiency - using `yield` is slower.
				++Queries;
				return new MultipleEnumerable(this, actor);
			}

			sealed class MultipleEnumerable : IEnumerable<T>
			{
				readonly TraitContainer<T> container;
				readonly uint actor;
				public MultipleEnumerable(TraitContainer<T> container, uint actor) { this.container = container; this.actor = actor; }
				public IEnumerator<T> GetEnumerator() { return new MultipleEnumerator(container, actor); }
				System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return GetEnumerator(); }
			}

			struct MultipleEnumerator : IEnumerator<T>
			{
				readonly List<uint> actorIDs;
				readonly List<T> traits;
				readonly uint actor;
				int index;
				public MultipleEnumerator(TraitContainer<T> container, uint actor)
					: this()
				{
					actorIDs = container.actorIDs;
					traits = container.traits;
					this.actor = actor;
					Reset();
				}

				public void Reset() { index = actorIDs.BinarySearchMany(actor) - 1; }
				public bool MoveNext() { return ++index < actorIDs.Count && actorIDs[index] == actor && traits[index] != null; }
				public T Current => traits[index];
				object System.Collections.IEnumerator.Current => Current;
				public void Dispose() { }
			}

			public IEnumerable<TraitPair<T>> All()
			{
				// PERF: Custom enumerator for efficiency - using `yield` is slower.
				++Queries;
				return new AllEnumerable(this);
			}

			public IEnumerable<Actor> SyncedActors()
			{
				// All the traits of an actor are next to each other.
				for (var i = 0; i < actors.Count;)
				{
					var actor = actors[i];
					if (actor == null)
					{
						i++;
						continue;
					}

					yield return actor;
					i += actor.SyncHashes.Length;
				}
			}

			public IEnumerable<Actor> Actors()
			{
				++Queries;
				Actor last = null;
				for (var i = 0; i < actors.Count; i++)
				{
					var current = actors[i];
					if (current == null || current == last)
						continue;

					yield return current;
					last = current;
				}
			}

			public IEnumerable<Actor> Actors(Func<T, bool> predicate)
			{
				++Queries;
				Actor last = null;

				for (var i = 0; i < actors.Count; i++)
				{
					var current = actors[i];
					if (current == null || current == last || !predicate(traits[i]))
						continue;

					yield return current;
					last = current;
				}
			}

			readonly struct AllEnumerable : IEnumerable<TraitPair<T>>
			{
				readonly TraitContainer<T> container;
				public AllEnumerable(TraitContainer<T> container) { this.container = container; }
				public IEnumerator<TraitPair<T>> GetEnumerator() { return new AllEnumerator(container); }
				System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return GetEnumerator(); }
			}

			struct AllEnumerator : IEnumerator<TraitPair<T>>
			{
				readonly List<Actor> actors;
				readonly List<T> traits;
				int index;
				public AllEnumerator(TraitContainer<T> container)
					: this()
				{
					actors = container.actors;
					traits = container.traits;
					Reset();
				}

				public void Reset() { index = -1; }
				public bool MoveNext()
				{
					while (++index < actors.Count)
						if (actors[index] != null)
							return true;

					return false;
				}

				public TraitPair<T> Current => new(actors[index], traits[index]);
				object System.Collections.IEnumerator.Current => Current;
				public void Dispose() { }
			}

			public bool RemoveActor(uint actor)
			{
				// Several traits of the actor can share this container.
				if (lastRemovedActor == actor)
					return false;

				lastRemovedActor = actor;
				for (var i = actorIDs.BinarySearchMany(actor); i < actorIDs.Count && actorIDs[i] == actor; i++)
				{
					if (actors[i] == null)
						continue;

					actors[i] = null;
					traits[i] = default;
					if (states != null)
						states[i] = Asleep;

					removed++;
				}

				if (compactRequested || removed < 32 || removed * 16 < actors.Count)
					return false;

				compactRequested = true;
				return true;
			}

			public void Compact()
			{
				compactRequested = false;
				removed = 0;

				// Move whole blocks of remaining entries at once.
				var count = actors.Count;
				var kept = 0;
				var start = 0;
				while (start < count)
				{
					if (actors[start] == null)
					{
						start++;
						continue;
					}

					var end = start + 1;
					while (end < count && actors[end] != null)
						end++;

					if (kept != start)
					{
						Move(actors, start, end, kept);
						Move(actorIDs, start, end, kept);
						Move(traits, start, end, kept);
						if (states != null)
							Move(states, start, end, kept);
					}

					kept += end - start;
					start = end;
				}

				actors.RemoveRange(kept, count - kept);
				actorIDs.RemoveRange(kept, count - kept);
				traits.RemoveRange(kept, count - kept);
				states?.RemoveRange(kept, count - kept);
			}

			static void Move<TItem>(List<TItem> list, int start, int end, int destination)
			{
				var span = CollectionsMarshal.AsSpan(list);
				span[start..end].CopyTo(span[destination..]);
			}

			public void Wake(Actor actor, T trait)
			{
				for (var i = actorIDs.BinarySearchMany(actor.ActorID); i < actors.Count && actors[i] == actor; i++)
				{
					if (!ReferenceEquals(traits[i], trait))
						continue;

					if (states[i] == Asleep)
						states[i] = Awake;

					return;
				}
			}

			public void TickAwake()
			{
				var start = PerfTickLogger.GetTimestamp();

				// The lists may grow while ticking, and a trait may wake up another one further down the list
				// (which must then tick during this same pass), so nothing can be cached between two iterations.
				for (var i = 0; i < states.Count; i++)
				{
					if (states[i] == Asleep)
					{
						var skip = CollectionsMarshal.AsSpan(states)[i..].IndexOfAny(AlwaysAwake, Awake);
						if (skip < 0)
							return;

						i += skip;
					}

					var actor = actors[i];
					var trait = traits[i];
					var canSleep = states[i] == Awake;
					((ITick)trait).Tick(actor);

					// The trait may have moved if its own tick added traits to an existing actor.
					if (canSleep && ((ISleepingTick)trait).CanSleep(actor) && i < traits.Count && ReferenceEquals(traits[i], trait))
						states[i] = Asleep;

					start = PerfTickLogger.LogLongTick(start, "Trait", trait);
				}
			}

			public void ApplyToAll(Action<Actor, T> action)
			{
				for (var i = 0; i < actors.Count; i++)
					if (actors[i] != null)
						action(actors[i], traits[i]);
			}

			public void ApplyToAllTimed(Action<Actor, T> action, string text)
			{
				var start = PerfTickLogger.GetTimestamp();
				for (var i = 0; i < actors.Count; i++)
				{
					var actor = actors[i];
					if (actor == null)
						continue;

					var trait = traits[i];
					action(actor, trait);

					start = PerfTickLogger.LogLongTick(start, text, trait);
				}
			}
		}
	}
}
