using System;
using System.Collections.Generic;
using UnityEngine;

namespace Panahon.V2.Data
{
    [Serializable]
    public class EraTileNodeData
    {
        public int Index;
        public TileKind TileKind;
        public Vector2 MapPercentPosition;
        public Vector3 WorldPosition2_5D;
        public int ElevationLevel;
        public int[] OutgoingConnections = Array.Empty<int>();
    }

    [Serializable]
    public struct JunctionRuleData
    {
        public int NodeIndex;
        public int FromNodeIndex;
        public int TargetNodeIndex;
    }

    /// <summary>
    /// Data-driven Era definition holding all 25 spatial nodes, lighting theme, and directed path rules.
    /// </summary>
    [CreateAssetMenu(fileName = "EraDefinition", menuName = "PANAHON V2/Era Definition")]
    public class EraDefinitionSO : ScriptableObject
    {
        public EraId EraId;
        public string EraKey;
        public string DisplayName;
        public string YearSpan;
        public string SceneName;
        public Color PrimaryAccentColor = Color.white;
        public Color AmbientLightColor = new Color(0.18f, 0.14f, 0.12f, 1f);
        public Color BackdropTintColor = new Color(0.08f, 0.06f, 0.05f, 1f);
        public int DefaultLoopTarget;
        public string PathMode = "loop";
        public List<EraTileNodeData> Nodes = new List<EraTileNodeData>();
        public List<JunctionRuleData> JunctionRules = new List<JunctionRuleData>();

        public EraTileNodeData GetNode(int index)
        {
            if (index < 0 || index >= Nodes.Count) return null;
            return Nodes[index];
        }
    }
}
