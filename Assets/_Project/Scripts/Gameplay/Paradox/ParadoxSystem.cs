using System;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.Gameplay.Paradox
{
    public struct ParadoxOutcome
    {
        public int OldParadox;
        public int NewParadox;
        public bool TriggeredMinorFriction;
        public bool TriggeredTemporalStrain;
        public bool TriggeredDangerDraw;
        public bool TriggeredCriticalBreach;
        public bool TriggeredTimelineCollapse;
    }

    /// <summary>
    /// Enforces Individual Paradox Meter (0-5) escalation and Shared Timeline Meter (0-5, Collapse at >5).
    /// </summary>
    public class ParadoxSystem
    {
        private readonly GameBalanceConfigSO balance;
        private readonly ParadoxRuleSetSO rules;

        public event Action<OperativeMatchState, ParadoxOutcome> OnParadoxChanged;
        public event Action<int> OnTimelineMeterChanged;
        public event Action<int> OnTimelineCollapsed;

        public ParadoxSystem(GameBalanceConfigSO balanceConfig, ParadoxRuleSetSO paradoxRules)
        {
            balance = balanceConfig;
            rules = paradoxRules;
        }

        public int MaxParadox => balance != null ? balance.MaxParadox : 5;
        public int MaxTimelineBreach => balance != null ? balance.MaxTimelineBreach : 5;
        public int MaxEnergy => balance != null ? balance.MaxEnergy : 10;

        public void ModifyEnergy(OperativeMatchState operative, int delta, bool momentumActive = false)
        {
            if (operative == null) return;
            operative.Energy = Mathf.Clamp(operative.Energy + delta, 0, MaxEnergy);
            operative.Stranded = operative.Health <= 0 || (operative.Energy <= 0 && !momentumActive);
        }

        public void ModifyHealth(OperativeMatchState operative, int delta)
        {
            if (operative == null) return;
            operative.Health = Mathf.Clamp(operative.Health + delta, 0, OperativeMatchState.MaxHealth);
            operative.Stranded = operative.Health <= 0 || operative.Energy <= 0;
        }

        public ParadoxOutcome ModifyParadox(MatchStateSnapshot match, OperativeMatchState operative, int delta, GameStateMachine stateMachine = null)
        {
            var outcome = new ParadoxOutcome();
            if (match == null || operative == null) return outcome;

            int oldVal = operative.Paradox;
            int newVal = Mathf.Clamp(oldVal + delta, 0, MaxParadox);
            operative.Paradox = newVal;

            outcome.OldParadox = oldVal;
            outcome.NewParadox = newVal;

            int minorThresh = rules != null ? rules.MinorFrictionThreshold : 2;
            int strainThresh = rules != null ? rules.TemporalStrainThreshold : 3;
            int strainLoss = rules != null ? rules.TemporalStrainEnergyLoss : 2;
            int anomalyThresh = rules != null ? rules.AnomalyTriggerThreshold : 4;
            int breachThresh = rules != null ? rules.CriticalBreachThreshold : 5;
            int breachTimeline = rules != null ? rules.CriticalBreachTimelinePenalty : 2;
            int breachReset = rules != null ? rules.CriticalBreachResetLevel : 2;
            bool breachStun = rules == null || rules.CriticalBreachStunsOperative;

            if (newVal >= minorThresh && oldVal < minorThresh)
            {
                outcome.TriggeredMinorFriction = true;
            }

            if (newVal >= strainThresh && oldVal < strainThresh)
            {
                outcome.TriggeredTemporalStrain = true;
                ModifyEnergy(operative, -strainLoss);
            }

            if (newVal >= anomalyThresh && oldVal < anomalyThresh)
            {
                outcome.TriggeredDangerDraw = true;
            }

            if (newVal >= breachThresh)
            {
                outcome.TriggeredCriticalBreach = true;
                if (breachStun) operative.SkipNextTurn = true;
                operative.Paradox = breachReset;
                outcome.NewParadox = operative.Paradox;
                outcome.TriggeredTimelineCollapse = ModifyTimelineMeter(match, breachTimeline, stateMachine);
            }

            OnParadoxChanged?.Invoke(operative, outcome);
            return outcome;
        }

        public bool ModifyTimelineMeter(MatchStateSnapshot match, int delta, GameStateMachine stateMachine = null)
        {
            if (match == null) return false;
            match.TimelineMeter = Mathf.Max(0, match.TimelineMeter + delta);
            OnTimelineMeterChanged?.Invoke(match.TimelineMeter);

            if (match.TimelineMeter > MaxTimelineBreach)
            {
                match.GameOver = true;
                match.EndReason = "collapse";
                stateMachine?.TryTransitionTo(GameState.GameOver, $"Timeline collapse ({match.TimelineMeter} > {MaxTimelineBreach})");
                OnTimelineCollapsed?.Invoke(match.TimelineMeter);
                return true;
            }
            return false;
        }

        public ParadoxOutcome TriggerParadoxTile(MatchStateSnapshot match, OperativeMatchState operative, GameStateMachine stateMachine = null)
        {
            return ModifyParadox(match, operative, 1, stateMachine);
        }
    }
}
