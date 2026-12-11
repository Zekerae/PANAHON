using System;
using System.Collections.Generic;
using Panahon.V2.Data;

namespace Panahon.V2.Gameplay.Cards
{
    /// <summary>
    /// Manages seeded per-era Clue/Decoy, Event, and Danger decks, the 3-card Face-Up Clue Display,
    /// Global Temporal Glitch cross-era randomization, and the 3-card clue hand limit.
    /// </summary>
    public class DeckService
    {
        private readonly GameRegistrySO registry;
        private readonly System.Random rng;
        private readonly Dictionary<EraId, List<ClueCardSO>> clueDecks = new Dictionary<EraId, List<ClueCardSO>>();
        private readonly Dictionary<EraId, List<ClueCardSO>> faceUpDisplays = new Dictionary<EraId, List<ClueCardSO>>();
        private readonly Dictionary<EraId, List<EventCardSO>> eventDecks = new Dictionary<EraId, List<EventCardSO>>();
        private readonly Dictionary<EraId, List<DangerCardSO>> dangerDecks = new Dictionary<EraId, List<DangerCardSO>>();

        public int MaxClueHandSize => registry != null && registry.BalanceConfig != null ? registry.BalanceConfig.MaxClueHandSize : 3;
        public int FaceUpCount => registry != null && registry.BalanceConfig != null ? registry.BalanceConfig.FaceUpClueCount : 3;

        public DeckService(GameRegistrySO gameRegistry, int seed)
        {
            registry = gameRegistry;
            rng = new System.Random(seed);
            InitializeDecks();
        }

        private void InitializeDecks()
        {
            for (int e = 0; e < 4; e++)
            {
                EraId era = (EraId)e;
                var clues = new List<ClueCardSO>();
                var events = new List<EventCardSO>();
                var dangers = new List<DangerCardSO>();

                if (registry != null)
                {
                    foreach (var c in registry.Clues) if (c != null && c.Era == era) clues.Add(c);
                    foreach (var ev in registry.Events) if (ev != null && ev.Era == era) events.Add(ev);
                    foreach (var d in registry.Dangers) if (d != null && d.Era == era) dangers.Add(d);
                }

                Shuffle(clues);
                Shuffle(events);
                Shuffle(dangers);

                clueDecks[era] = clues;
                eventDecks[era] = events;
                dangerDecks[era] = dangers;
                faceUpDisplays[era] = new List<ClueCardSO>(FaceUpCount);
                ReplenishFaceUp(era);
            }
        }

        public EraId ResolveEffectiveDrawEra(MatchStateSnapshot match, EraId requestedEra)
        {
            if (match != null && match.TemporalGlitchTurns > 0)
            {
                return (EraId)rng.Next(0, 4);
            }
            return requestedEra;
        }

        public IReadOnlyList<ClueCardSO> GetFaceUpClues(EraId era)
        {
            return faceUpDisplays.TryGetValue(era, out var list) ? list : Array.Empty<ClueCardSO>();
        }

        public ClueCardSO TakeFaceUpClue(EraId era, string cardId)
        {
            if (!faceUpDisplays.TryGetValue(era, out var faceUp)) return null;
            int idx = faceUp.FindIndex(c => c != null && c.CardId == cardId);
            if (idx < 0) return null;

            ClueCardSO picked = faceUp[idx];
            faceUp.RemoveAt(idx);
            if (clueDecks.TryGetValue(era, out var deck))
            {
                deck.Remove(picked);
            }
            ReplenishFaceUp(era);
            return picked;
        }

        public ClueCardSO DrawBlindClue(MatchStateSnapshot match, EraId requestedEra)
        {
            EraId era = ResolveEffectiveDrawEra(match, requestedEra);
            if (!clueDecks.TryGetValue(era, out var deck) || deck.Count == 0) return null;

            // Draw from outside face-up display when possible
            var faceUp = faceUpDisplays[era];
            int drawIndex = -1;
            for (int i = 0; i < deck.Count; i++)
            {
                if (!faceUp.Contains(deck[i]))
                {
                    drawIndex = i;
                    break;
                }
            }
            if (drawIndex < 0) drawIndex = 0;

            ClueCardSO card = deck[drawIndex];
            deck.RemoveAt(drawIndex);
            faceUp.Remove(card);
            ReplenishFaceUp(era);
            return card;
        }

        public List<ClueCardSO> PeekTopClues(EraId era, int count)
        {
            var result = new List<ClueCardSO>();
            if (!clueDecks.TryGetValue(era, out var deck)) return result;
            int take = Math.Min(count, deck.Count);
            for (int i = 0; i < take; i++) result.Add(deck[i]);
            return result;
        }

        public void ReturnClueToDeck(ClueCardSO card)
        {
            if (card == null) return;
            if (!clueDecks.TryGetValue(card.Era, out var deck)) return;
            if (!deck.Contains(card))
            {
                deck.Add(card);
                Shuffle(deck);
                ReplenishFaceUp(card.Era);
            }
        }

        public bool IsHandFull(OperativeMatchState operative)
        {
            return operative != null && operative.HeldClueCardIds.Count >= MaxClueHandSize;
        }

        public bool TryAddClueToHand(OperativeMatchState operative, ClueCardSO card)
        {
            if (operative == null || card == null) return false;
            if (IsHandFull(operative)) return false;
            operative.HeldClueCardIds.Add(card.CardId);
            return true;
        }

        public string DiscardClueAt(OperativeMatchState operative, int handIndex)
        {
            if (operative == null || handIndex < 0 || handIndex >= operative.HeldClueCardIds.Count) return null;
            string removedId = operative.HeldClueCardIds[handIndex];
            operative.HeldClueCardIds.RemoveAt(handIndex);
            ClueCardSO so = FindClueById(removedId);
            if (so != null) ReturnClueToDeck(so);
            return removedId;
        }

        public EventCardSO DrawEventCard(MatchStateSnapshot match, EraId requestedEra)
        {
            EraId era = ResolveEffectiveDrawEra(match, requestedEra);
            if (!eventDecks.TryGetValue(era, out var deck) || deck.Count == 0)
            {
                RefillEventDeck(era);
                deck = eventDecks[era];
            }
            if (deck.Count == 0) return null;
            EventCardSO card = deck[0];
            deck.RemoveAt(0);
            return card;
        }

        public DangerCardSO DrawDangerCard(MatchStateSnapshot match, EraId requestedEra)
        {
            EraId era = ResolveEffectiveDrawEra(match, requestedEra);
            if (!dangerDecks.TryGetValue(era, out var deck) || deck.Count == 0)
            {
                RefillDangerDeck(era);
                deck = dangerDecks[era];
            }
            if (deck.Count == 0) return null;
            DangerCardSO card = deck[0];
            deck.RemoveAt(0);
            return card;
        }

        public bool HasBlindClue(EraId era)
        {
            if (!clueDecks.TryGetValue(era, out var deck)) return false;
            var faceUp = faceUpDisplays.TryGetValue(era, out var list) ? list : new List<ClueCardSO>();
            for (int i = 0; i < deck.Count; i++) if (!faceUp.Contains(deck[i])) return true;
            return false;
        }

        public ClueCardSO ClaimClueById(EraId era, string cardId)
        {
            if (!clueDecks.TryGetValue(era, out var deck)) return null;
            int idx = deck.FindIndex(c => c != null && c.CardId == cardId);
            if (idx < 0) return null;
            var picked = deck[idx];
            deck.RemoveAt(idx);
            if (faceUpDisplays.TryGetValue(era, out var faceUp)) faceUp.Remove(picked);
            ReplenishFaceUp(era);
            return picked;
        }

        public List<ClueCardSO> GetDeckSnapshot(EraId era)
        {
            return clueDecks.TryGetValue(era, out var deck) ? new List<ClueCardSO>(deck) : new List<ClueCardSO>();
        }

        public DangerCardSO FindDangerById(string cardId)
        {
            if (registry == null || string.IsNullOrEmpty(cardId)) return null;
            for (int i = 0; i < registry.Dangers.Count; i++)
                if (registry.Dangers[i] != null && registry.Dangers[i].CardId == cardId) return registry.Dangers[i];
            return null;
        }

        public EventCardSO FindEventById(string cardId)
        {
            if (registry == null || string.IsNullOrEmpty(cardId)) return null;
            for (int i = 0; i < registry.Events.Count; i++)
                if (registry.Events[i] != null && registry.Events[i].CardId == cardId) return registry.Events[i];
            return null;
        }

        public ClueCardSO FindClueById(string cardId)
        {
            if (registry == null || string.IsNullOrEmpty(cardId)) return null;
            for (int i = 0; i < registry.Clues.Count; i++)
            {
                if (registry.Clues[i] != null && registry.Clues[i].CardId == cardId) return registry.Clues[i];
            }
            return null;
        }

        private void ReplenishFaceUp(EraId era)
        {
            if (!faceUpDisplays.TryGetValue(era, out var faceUp) || !clueDecks.TryGetValue(era, out var deck)) return;
            for (int i = 0; i < deck.Count && faceUp.Count < FaceUpCount; i++)
            {
                if (!faceUp.Contains(deck[i])) faceUp.Add(deck[i]);
            }
        }

        private void RefillEventDeck(EraId era)
        {
            var list = eventDecks[era];
            list.Clear();
            if (registry != null)
            {
                foreach (var ev in registry.Events) if (ev != null && ev.Era == era) list.Add(ev);
            }
            Shuffle(list);
        }

        private void RefillDangerDeck(EraId era)
        {
            var list = dangerDecks[era];
            list.Clear();
            if (registry != null)
            {
                foreach (var d in registry.Dangers) if (d != null && d.Era == era) list.Add(d);
            }
            Shuffle(list);
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
