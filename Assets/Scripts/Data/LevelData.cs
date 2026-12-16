using System;
using UnityEngine;

namespace tmkoc.bouncetorescue
{
    public enum PadColor { Purple, Orange, Blue }
    public enum MoveAxis { X, Y }
    public enum CharacterKind { Bear, Puppy, Duck, Kitten, Rabbit, Fox, Hedgehog, Explorer, Both }
    public enum MechanismKind { Lift, Bridge, Canal, Basket, Gate, Train, MainGate }
    public enum RewardKind { Sticker, Badge }

    /// <summary>Automatic back-and-forth movement along one axis (dwell at each end, eased travel). Game units, y down.</summary>
    [Serializable]
    public struct MoveSpec
    {
        public bool enabled;
        public MoveAxis axis;
        public float a, b;          // end positions (x for X axis, y for Y axis)
        public float travel;        // seconds from end to end
        public float dwell;         // seconds paused at each end
        public float phase;         // seconds offset into the cycle

        public static MoveSpec Move(MoveAxis axis, float a, float b, float travel, float dwell, float phase = 0f)
            => new MoveSpec { enabled = true, axis = axis, a = a, b = b, travel = travel, dwell = dwell, phase = phase };
        public float Cycle => 2f * (dwell + travel);
    }

    /// <summary>A pad that rises on a lift stand once the first target is hit (levels 5 and 10).</summary>
    [Serializable]
    public struct LiftSpec { public bool enabled; public float y0, y1; }

    /// <summary>Bounce pad (rebound e), or a fixed angled panel (angle != 0). x, y = centre, game units, y down; angle in radians.</summary>
    [Serializable]
    public struct PadSpec
    {
        public float x, y, w, h, angle, bounce;
        public PadColor color;
        public MoveSpec move;
        public LiftSpec lift;
    }

    /// <summary>Low padded block (rounded collider) or padded barrier (taller, may move).</summary>
    [Serializable]
    public struct BlockSpec
    {
        public float x, y, w, h, bounce;
        public MoveSpec move;
    }

    /// <summary>Round release button. Hit by a ball that has already bounced off a pad; "needs" = id of the target that must be done first.</summary>
    [Serializable]
    public struct TargetSpec
    {
        public string id;
        public float x, y, r;
        public int number;          // 1 / 2 label on staged levels, 0 = none
        public string needs;
        public MoveSpec move;
    }

    /// <summary>A validated launch (degrees above horizontal, power 0..1) used by the idle / level-1 demo and the editor tests.</summary>
    [Serializable]
    public struct HintShot { public bool valid; public float angleDeg, power, phase; }

    /// <summary>One of the ten levels (all numbers are in game units of the 1280 x 720 course, y down, from the GDD).</summary>
    [CreateAssetMenu(fileName = "Level", menuName = "BounceToRescue/Level")]
    public class LevelData : ScriptableObject
    {
        public string title;
        public string objective;
        public string tip;
        public RewardKind reward;
        public string rewardTitle;
        public CharacterKind character;
        public MechanismKind mechanism;
        public Vector2 launcher = new Vector2(150f, 250f);
        public PadSpec[] pads = new PadSpec[0];
        public BlockSpec[] blocks = new BlockSpec[0];
        public PadSpec[] panels = new PadSpec[0];
        public BlockSpec[] barriers = new BlockSpec[0];
        public TargetSpec[] targets = new TargetSpec[0];
        public string finalTarget = "t";
        public float cableToX = 1130f;
        [Tooltip("Shot that solves stage 1 / stage 2 (found by the editor solver), for the demo hand.")]
        public HintShot hintStage1, hintStage2;

        [Tooltip("Target only counts after the ball has hit a panel first (level 8).")]
        public bool requirePanelHit;

        public bool Staged => targets != null && targets.Length > 1;
    }
}
