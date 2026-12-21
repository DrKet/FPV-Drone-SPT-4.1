using System;
using System.Collections.Generic;
using FPVDroneModClient.Flight;
using UnityEngine;
using Phase = FPVDroneModClient.Bots.AutopilotRules.StrikePhase;

namespace FPVDroneModClient.Bots
{
    // The ways a bot's strike drone comes in (George, 2026-12-20: not the same straight line every time). Pure, for
    // Checks/FlightChecks.
    public enum AttackStyle
    {
        Swing,    // curves round to a side or behind, at a distance and height that drift
        LowRun,   // a few metres off the ground, then pops up and dives
        HighDrop, // well above the trees, creeps nearly overhead, drops steeply
        FlyBy     // passes the target as if it missed, loops round and hits from the far side
    }

    // The numbers rolled for one drone, so no two attacks look the same.
    public class AttackPlan
    {
        public AttackStyle Style;
        public float Speed;        // share of cruise speed on the way in
        public float CruiseHeight; // m over launch or target (swing, fly-by)
        public float LowHeight;    // m over the ground (low run)
        public float HighHeight;   // m over the target (high drop)
        public float WeaveSide;    // share of the model's side speed
        public float WeaveRate;    // weaves a second
        public float Phase;        // radians: where in its waves this drone starts
        public float Side;         // +1 or -1: which side it passes on

        public static AttackPlan Roll(AttackStyle style, Func<float> random)
        {
            return new AttackPlan
            {
                Style = style,
                Speed = Mathf.Lerp(0.45f, 1f, random()),
                CruiseHeight = Mathf.Lerp(AutopilotRules.StrikeCruiseMin, AutopilotRules.StrikeCruiseMax, random()),
                LowHeight = Mathf.Lerp(3f, 6f, random()),
                HighHeight = Mathf.Lerp(38f, 52f, random()),
                WeaveSide = Mathf.Lerp(0.35f, 0.8f, random()),
                WeaveRate = Mathf.Lerp(0.25f, 0.6f, random()),
                Phase = random() * 6f,
                Side = random() < 0.5f ? -1f : 1f
            };
        }

        /// <summary>The same drone flying a plain swing: for a dive that has to come from one direction.</summary>
        public AttackPlan AsSwing()
        {
            var copy = (AttackPlan)MemberwiseClone();
            copy.Style = AttackStyle.Swing;
            return copy;
        }
    }

    public static class AttackRules
    {
        public const float PopHeight = 12f;       // m over the target the low run pops to
        public const float HighStandOff = 10f;    // m out from the target the high drop starts from
        public const float HighClearHeight = 15f; // m the high drop climbs before it sets off (out of the trees)
        public const float HighDiveFlat = 16f;
        public const float HighGiveUpSeconds = 25f;
        public const float PassOffset = 15f;      // m the fly-by misses by
        public const float LongBow = 35f;         // m the high drop and fly-by bow out on the long way in
        public const float PassBeyond = 48f;      // m past the target it carries on
        public const float ForceSwingSpread = 45f; // degrees: a tighter direction than this is flown as a swing
        public const float WeaveStraight = 20f;   // m: no weaving from here to the hit
        public const float WeaveFade = 15f;
        public const float TurnRate = 130f * Mathf.Deg2Rad;     // how fast the aim swings round, a second
        public const float DiveTurnRate = 220f * Mathf.Deg2Rad;
        public const float AvoidTurn = 40f * Mathf.Deg2Rad;
        public const float LookAhead = 14f;       // m the low run looks for trees and walls

        /// <summary>One of the four at random (0 to 1), never the last one again.</summary>
        public static AttackStyle PickStyle(float random, AttackStyle? last)
        {
            var styles = new List<AttackStyle>();
            foreach (AttackStyle style in System.Enum.GetValues(typeof(AttackStyle)))
            {
                if (style != last)
                    styles.Add(style);
            }
            return styles[Mathf.Min((int)(Mathf.Clamp01(random) * styles.Count), styles.Count - 1)];
        }

        private static float SwingRadius(AttackPlan plan, float radius, float elapsed)
        {
            return radius * (1f + 0.25f * Mathf.Sin(elapsed * 0.7f + plan.Phase));
        }

        // Sideways off the straight line while still far out, closing up on the way in: a curve, not a line.
        private static float Bow(float flatToTarget)
        {
            return Mathf.Clamp(0.6f * (flatToTarget - 30f), 0f, LongBow);
        }

        /// <summary>
        /// The phase after this frame's check. <paramref name="stage"/> is the second leg of a low run (the pop) or a
        /// fly-by (the way back).
        /// </summary>
        public static Phase NextPhase(AttackPlan plan, Phase phase, ref int stage, Vector3 launch, Vector3 position,
            Vector3 target, float elapsed, float bearing, float radius)
        {
            if (phase == Phase.Done || elapsed >= AutopilotRules.StrikeTimeoutSeconds)
                return Phase.Done;

            var flat = AutopilotRules.FlatDistance(position, target);
            switch (phase)
            {
                case Phase.None:
                    stage = 0;
                    return Phase.Takeoff;

                case Phase.Takeoff:
                    if (plan.Style != AttackStyle.HighDrop && flat <= AutopilotRules.StrikeCloseDive)
                        return Phase.Dive;
                    var clear = plan.Style == AttackStyle.LowRun ? launch.y + plan.LowHeight
                        : plan.Style == AttackStyle.HighDrop ? launch.y + HighClearHeight
                        : AutopilotRules.CruiseAltitude(launch, target, plan.CruiseHeight) - AutopilotRules.StrikeTakeoffBand;
                    return position.y >= clear ? Phase.Cruise : Phase.Takeoff;

                case Phase.Cruise:
                    switch (plan.Style)
                    {
                        case AttackStyle.LowRun:
                            if (stage == 0)
                            {
                                if (ApproachRules.ReadyToDive(target, position, bearing, radius))
                                    stage = 1;
                                return Phase.Cruise;
                            }
                            return position.y >= target.y + PopHeight - 2f || flat <= 12f ? Phase.Dive : Phase.Cruise;

                        case AttackStyle.HighDrop:
                            var high = position.y >= target.y + plan.HighHeight - 6f;
                            return flat <= HighDiveFlat && (high || elapsed >= HighGiveUpSeconds) ? Phase.Dive : Phase.Cruise;

                        case AttackStyle.FlyBy:
                            if (stage == 0)
                            {
                                var along = AutopilotRules.FlatDirection(launch, target);
                                if (Vector3.Dot(position - target, along) >= 0f)
                                    stage = 1;
                                return Phase.Cruise;
                            }
                            return flat >= PassBeyond - 12f ? Phase.Dive : Phase.Cruise;

                        default:
                            return ApproachRules.ReadyToDive(target, position, bearing, SwingRadius(plan, radius, elapsed))
                                ? Phase.Dive : Phase.Cruise;
                    }

                default:
                    return phase;
            }
        }

        /// <summary>The point the drone heads for: on its way in, or the target itself in the dive.</summary>
        public static Vector3 Goal(AttackPlan plan, Phase phase, int stage, Vector3 launch, Vector3 position, Vector3 target,
            float groundY, float elapsed, float bearing, float radius)
        {
            if (phase == Phase.Dive)
                return target;
            if (phase != Phase.Takeoff && phase != Phase.Cruise)
                return position;

            var cruise = AutopilotRules.CruiseAltitude(launch, target, plan.CruiseHeight);
            var along = AutopilotRules.FlatDirection(launch, target);
            var across = new Vector3(-along.z, 0f, along.x) * plan.Side;
            var bow = Bow(AutopilotRules.FlatDistance(position, target));
            switch (plan.Style)
            {
                case AttackStyle.LowRun:
                    return stage == 0
                        ? ApproachRules.SwingGoal(target, position, bearing, radius, groundY + plan.LowHeight)
                        : ApproachRules.OrbitPoint(target, bearing, radius * 0.5f, target.y + PopHeight);

                case AttackStyle.HighDrop:
                    return ApproachRules.OrbitPoint(target, bearing, HighStandOff, target.y + plan.HighHeight) + across * bow;

                case AttackStyle.FlyBy:
                    var goal = target + across * (stage > 0 ? PassOffset : PassOffset + bow);
                    if (stage > 0)
                        goal += along * PassBeyond;
                    goal.y = cruise;
                    return goal;

                default:
                    return ApproachRules.SwingGoal(target, position, bearing, SwingRadius(plan, radius, elapsed),
                        cruise + 4f * Mathf.Sin(elapsed * 1.1f + plan.Phase));
            }
        }

        /// <summary>The flight input: the speed that comes and goes, the weave, and the boost at the end.</summary>
        public static FlightInput Input(AttackPlan plan, Phase phase, int stage, Vector3 position, Vector3 goal,
            Vector3 target, float elapsed)
        {
            var weave = plan.WeaveSide * Mathf.Sin(elapsed * plan.WeaveRate * 2f * Mathf.PI + plan.Phase);
            switch (phase)
            {
                case Phase.Takeoff:
                    // Steep and straight: out of the trees first.
                    return new FlightInput { Forward = AutopilotRules.StrikeTakeoffForward, Climb = AutopilotRules.StrikeTakeoffClimb };

                case Phase.Cruise:
                    var input = new FlightInput
                    {
                        Forward = Mathf.Clamp(plan.Speed * (1f + 0.2f * Mathf.Sin(elapsed * 0.8f + plan.Phase * 1.7f)), 0.4f, 1f),
                        Side = weave,
                        Climb = Mathf.Clamp((goal.y - position.y) / 4f, -1f, 1f)
                    };
                    if (plan.Style == AttackStyle.HighDrop)
                        input.Forward = Mathf.Min(input.Forward, Mathf.Clamp(AutopilotRules.FlatDistance(position, goal) / 25f, 0.25f, 1f));
                    if (plan.Style == AttackStyle.LowRun && stage > 0)
                    {
                        input.Forward = 0.8f;
                        input.Climb = 1f;
                    }
                    return input;

                case Phase.Dive:
                    var distance = Vector3.Distance(position, target);
                    return new FlightInput
                    {
                        Forward = 1f,
                        Side = weave * Mathf.Clamp01((distance - WeaveStraight) / WeaveFade),
                        Boost = distance <= AutopilotRules.StrikeBoostDistance
                    };

                default:
                    return default;
            }
        }

        /// <summary>The direction to aim along: the climb pitch while taking off, otherwise straight at the goal.</summary>
        public static Vector3 Aim(Phase phase, Vector3 position, Vector3 goal)
        {
            if (phase != Phase.Takeoff)
                return AutopilotRules.Direction(position, goal);
            var pitch = AutopilotRules.StrikeClimbPitchDegrees * Mathf.Deg2Rad;
            return AutopilotRules.FlatDirection(position, goal) * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
        }

        /// <summary>Swings an aim yaw toward the wanted one, the short way, no further than maxStep.</summary>
        public static float TurnToward(float current, float wanted, float maxStep)
        {
            return FlightMath.WrapPi(current + Mathf.Clamp(FlightMath.AngleDelta(current, wanted), -maxStep, maxStep));
        }

        /// <summary>
        /// A tree or a wall ahead on a low run: the yaw to add to get round it, or (boxed in) slow down and hop over.
        /// </summary>
        public static float Avoid(ref FlightInput input, bool ahead, bool rightBlocked, bool leftBlocked)
        {
            if (!ahead)
                return 0f;
            if (!rightBlocked)
                return AvoidTurn;
            if (!leftBlocked)
                return -AvoidTurn;
            input.Forward = 0.2f;
            input.Side = 0f;
            input.Climb = 1f;
            return 0f;
        }
    }
}
