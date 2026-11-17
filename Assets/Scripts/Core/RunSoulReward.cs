using System;
using UnityEngine;

public static class RunSoulReward
{
    public static int Calculate(RunData run)
    {
        if (run == null) return 0;
        int stage = Mathf.Clamp(run.highestReachedStage, 0, 5);
        int room = stage > 0 ? Mathf.Clamp(run.highestReachedSubStage, 0, 6) : 0;
        // Reward learning/progress without making immediate deaths profitable.
        long total = Math.Max(0, run.killCount)
            + (long)Math.Max(0, run.eliteKillCount) * 6
            + (long)Math.Max(0, run.midBossKillCount) * 16
            + (long)Math.Max(0, run.mainBossKillCount) * 40;
        if (total > 0) total += stage * 8 + room * 2;
        return (int)Math.Min(int.MaxValue, total);
    }
}
