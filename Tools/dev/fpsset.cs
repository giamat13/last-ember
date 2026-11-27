// Play mode: switch quality level (from env LE_Q, 0..3) with adaptive scale off, for FPS measurement.
var qm = LastEmber.Core.QualityManager.Instance;
int lvl = int.Parse(System.Environment.GetEnvironmentVariable("LE_Q") ?? "0");
qm.Adaptive = false;
qm.SetLevel(lvl);
return "set " + LastEmber.Core.QualityManager.LevelNames[lvl];
