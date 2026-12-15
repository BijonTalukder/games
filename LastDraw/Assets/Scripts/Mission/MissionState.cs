using System.Collections.Generic;
using UnityEngine;

namespace LastDraw
{
    public enum MissionStage { FindHouse, HouseFound, SilasDuel, Complete }

    /// <summary>Mission 01 progress that survives scene loads (town to duel and back): stage, story flags, checkpoint.</summary>
    public static class MissionState
    {
        public static MissionStage Stage = MissionStage.FindHouse;
        public static readonly HashSet<string> Flags = new HashSet<string>();
        public static readonly HashSet<string> Dead = new HashSet<string>();             // outlaws killed so far
        public static readonly HashSet<string> DeadAtCheckpoint = new HashSet<string>(); // restored when Jack dies
        public static Vector3 HouseReturn; public static float HouseReturnYaw; public static bool HasHouseReturn;   // where the door is, for LEAVE HOUSE
        /// <summary>0..100: how much of a gunman the valley takes Jack for. Shots and killings in town raise it, kindness lowers it.</summary>
        public static float Notoriety;
        public static bool HasCheckpoint;
        public static Vector3 Checkpoint;
        public static float CheckpointYaw;

        public static void Reset()
        {
            Stage = MissionStage.FindHouse; Notoriety = 0f; Flags.Clear(); Dead.Clear(); DeadAtCheckpoint.Clear(); HasCheckpoint = false; HasHouseReturn = false;
        }
        public static void SetFlag(string f) { Flags.Add(f); }
        public static bool Has(string f) => Flags.Contains(f);
        /// <summary>Clues to where the Miller place is (flags named clue_*). Each one tightens the search area on the map.</summary>
        public static int ClueCount { get { int n = 0; foreach (var f in Flags) if (f.StartsWith("clue_")) n++; return n; } }
        public static void SaveCheckpoint(Vector3 pos, float yaw = 0f) { HasCheckpoint = true; Checkpoint = pos; CheckpointYaw = yaw; DeadAtCheckpoint.Clear(); foreach (var d in Dead) DeadAtCheckpoint.Add(d); }

        public static string Objective(MissionStage s)
        {
            switch (s)
            {
                case MissionStage.FindHouse: return ClueCount == 0 ? "Find Jack's old house. Ask around: nobody has seen it in years" : "Find Jack's old house (clues: " + Mathf.Min(ClueCount, 3) + "/3)";
                case MissionStage.HouseFound: return "Silas Reed is waiting at the end of the street";
                case MissionStage.SilasDuel: return "Face Silas Reed";
                default: return "Mission complete";
            }
        }
    }
}
