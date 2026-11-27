var sw = System.Diagnostics.Stopwatch.StartNew();
LastEmber.EditorTools.ProjectSetup.Run();
LastEmber.EditorTools.PrototypeBuilder.BuildAll();
return "built in " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s";
