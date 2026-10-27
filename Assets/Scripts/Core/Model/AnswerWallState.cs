using System;
using Emberfall.Core.Json;

namespace Emberfall.Core.Model
{
    /// <summary>
    /// How long the player has stood at the answer wall in front of them (R81, AnswerWalls in Core/Progression).
    /// Saved from version 28 under the key `answerWall`, written only once it holds something, so a profile that was
    /// never walled serialises exactly as it did before version 28. With AnswerWallSwitch off nothing writes it.
    ///
    /// ONE WALL AT A TIME. The campaign is a line and only the first uncleared stage can be fought for a first clear,
    /// so one record is enough: a loss at another wall starts the record over for that wall, and the clear of the wall
    /// empties it.
    /// </summary>
    public sealed class AnswerWallState
    {
        /// <summary>The wall stage this record counts for. Empty means no wall.</summary>
        public string StageId = "";
        /// <summary>Walled sittings counted at that wall (AnswerWalls.RecordLoss), capped at AnswerWalls.MaxCount.</summary>
        public int Walled;
        /// <summary>Losses in a row at that wall since the last win, the last counted sitting or a long pause.</summary>
        public int Streak;
        /// <summary>Unix seconds of the last loss at that wall, and of the last walled sitting counted. Zero means never.</summary>
        public long LastLossAt, LastCountedAt;

        public bool IsEmpty
        {
            get { return string.IsNullOrEmpty(StageId) && Walled == 0 && Streak == 0 && LastLossAt == 0 && LastCountedAt == 0; }
        }

        public void Clear()
        {
            StageId = "";
            Walled = 0;
            Streak = 0;
            LastLossAt = 0;
            LastCountedAt = 0;
        }

        public JsonValue Write()
        {
            JsonValue o = JsonValue.NewObject();
            o.Set("stage", StageId);
            o.Set("walled", Walled);
            o.Set("streak", Streak);
            o.Set("lastLoss", LastLossAt);
            o.Set("lastCounted", LastCountedAt);
            return o;
        }

        /// <summary>Absent or damaged reads as never walled. Counts are clamped to what the rule can write.</summary>
        public static AnswerWallState Read(JsonValue j)
        {
            AnswerWallState s = new AnswerWallState();
            if (j == null || !j.IsObject) return s;
            s.StageId = j.GetString("stage", "") ?? "";
            s.Walled = Math.Max(0, Math.Min(AnswerWallLimits.MaxCount, j.GetInt("walled", 0)));
            s.Streak = Math.Max(0, Math.Min(AnswerWallLimits.MaxCount, j.GetInt("streak", 0)));
            s.LastLossAt = Math.Max(0L, j.GetLong("lastLoss", 0L));
            s.LastCountedAt = Math.Max(0L, j.GetLong("lastCounted", 0L));
            if (string.IsNullOrEmpty(s.StageId)) s.Clear();
            return s;
        }
    }

    /// <summary>The one cap the save and the rule share, kept in Model so the reader needs nothing from Progression.</summary>
    public static class AnswerWallLimits
    {
        public const int MaxCount = 999;
    }
}
