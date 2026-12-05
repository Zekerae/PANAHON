using System.Collections.Generic;
using Panahon.V2.Data;

namespace Panahon.V2.Gameplay
{
    /// <summary>
    /// Directed node-graph traversal helper matching gameEngine.js getNextTileIndex across all 25 era nodes.
    /// </summary>
    public static class EraGraphNavigator
    {
        public static int GetNextTileIndex(EraDefinitionSO era, int currentIdx, int previousIdx = -1, int direction = 1, int stepsTaken = 0)
        {
            if (era == null || era.Nodes == null || era.Nodes.Count == 0) return 0;
            int total = era.Nodes.Count;

            if (direction < 0)
            {
                return GetBackwardIndex(era, currentIdx, previousIdx, stepsTaken, total);
            }

            var node = era.GetNode(currentIdx);
            int[] targets = node != null ? node.OutgoingConnections : null;
            if (targets == null || targets.Length == 0) return (currentIdx + 1) % total;
            if (targets.Length == 1) return targets[0];

            if (previousIdx >= 0 && era.JunctionRules != null)
            {
                for (int i = 0; i < era.JunctionRules.Count; i++)
                {
                    var rule = era.JunctionRules[i];
                    if (rule.NodeIndex == currentIdx && rule.FromNodeIndex == previousIdx && Contains(targets, rule.TargetNodeIndex))
                    {
                        return rule.TargetNodeIndex;
                    }
                }
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != previousIdx) return targets[i];
            }
            return targets[0];
        }

        private static int GetBackwardIndex(EraDefinitionSO era, int currentIdx, int previousIdx, int stepsTaken, int total)
        {
            var incoming = new List<int>(4);
            for (int i = 0; i < total; i++)
            {
                var targets = era.Nodes[i].OutgoingConnections;
                if (targets != null && Contains(targets, currentIdx))
                {
                    incoming.Add(i);
                }
            }

            if (incoming.Count == 0) return (currentIdx - 1 + total) % total;
            if (incoming.Count == 1) return incoming[0];
            if (stepsTaken == 0 && previousIdx >= 0 && incoming.Contains(previousIdx)) return previousIdx;

            if (previousIdx >= 0 && era.JunctionRules != null)
            {
                for (int i = 0; i < era.JunctionRules.Count; i++)
                {
                    var rule = era.JunctionRules[i];
                    if (rule.NodeIndex == currentIdx && rule.TargetNodeIndex == previousIdx && incoming.Contains(rule.FromNodeIndex))
                    {
                        return rule.FromNodeIndex;
                    }
                }
            }

            for (int i = 0; i < incoming.Count; i++)
            {
                if (incoming[i] != previousIdx) return incoming[i];
            }
            return incoming[0];
        }

        private static bool Contains(int[] arr, int val)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] == val) return true;
            }
            return false;
        }
    }
}
