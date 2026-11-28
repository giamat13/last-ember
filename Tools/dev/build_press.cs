// Play mode: hold the left mouse button down (a real input event, like the player's click).
var ctx = LastEmber.Player.PlayerContext.Local;
var build = ctx.GetComponent<LastEmber.Building.BuildMode>();
var valid = (bool)typeof(LastEmber.Building.BuildMode).GetField("valid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(build);
var mouse = UnityEngine.InputSystem.Mouse.current ?? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
var state = new UnityEngine.InputSystem.LowLevel.MouseState();
state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, true);
UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, state);
return "ghost green=" + valid + " blocked=" + ctx.InputBlocked;
