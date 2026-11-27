// Play mode: report the current quality level and its averaged FPS (Editor Game view, so only a rough guide).
var qm = LastEmber.Core.QualityManager.Instance;
return LastEmber.Core.QualityManager.LevelNames[qm.Level] + " fps=" + qm.AverageFps.ToString("F1") + " res=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height;
