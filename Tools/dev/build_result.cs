// Play mode: release the button and report whether the campfire was placed.
var ctx = LastEmber.Player.PlayerContext.Local;
var mouse = UnityEngine.InputSystem.Mouse.current;
UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState());
return "placed=" + LastEmber.Building.PlacedStructures.All.Count
    + " still building=" + ctx.GetComponent<LastEmber.Building.BuildMode>().Active;
