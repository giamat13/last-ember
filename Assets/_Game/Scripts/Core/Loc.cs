using System.Collections.Generic;

namespace LastEmber.Core
{
    /// <summary>
    /// Single entry point for all player-facing text. English strings live here for the prototype;
    /// in phase 3 this is backed by Unity Localization string tables (Hebrew added later, RTL in TMP).
    /// </summary>
    public static class Loc
    {
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            {"game.title", "LAST EMBER"},
            {"game.tagline", "The last ember is all that stands between you and the night."},
            {"menu.start", "Start"},
            {"menu.continue", "Resume"},
            {"menu.settings", "Settings"},
            {"menu.quit", "Quit"},
            {"menu.mainmenu", "Main Menu"},
            {"menu.back", "Back"},
            {"menu.paused", "Paused"},
            {"menu.pause.status", "Day {0}  ·  {1}  ·  {2}"},
            {"menu.pause.hint", "Esc  —  back to the fire"},
            {"season.spring", "Spring"},
            {"season.summer", "Summer"},
            {"season.autumn", "Autumn"},
            {"season.winter", "Winter"},
            {"time.dawn", "Dawn"},
            {"time.morning", "Morning"},
            {"time.afternoon", "Afternoon"},
            {"time.evening", "Evening"},
            {"time.night", "Night"},
            {"settings.graphics", "Graphics"},
            {"settings.sensitivity", "Mouse sensitivity"},
            {"settings.volume", "Volume"},
            {"quality.Low", "Low"},
            {"quality.Medium", "Medium"},
            {"quality.High", "High"},
            {"quality.Ultra", "Ultra"},
            {"hud.interact", "[E] {0}"},
            {"hud.drink", "Drink (hold)"},
            {"hud.break", "Break off a small branch (hold)"},
            {"world.tree", "Tree"},
            {"hud.pickup", "Take"},
            {"hud.light", "Light fire (hold)"},
            {"hud.addfuel", "Add stick"},
            {"hud.cook", "Cook meat"},
            {"hud.butcher", "Butcher"},
            {"hud.gather", "Gather"},
            {"hud.weight", "Weight {0:0.0} / {1:0} kg"},
            {"hud.inventory", "Bag"},
            {"hud.crafting", "Ideas"},
            {"hud.craft", "Make"},
            {"hud.need", "Needs: {0}"},
            {"hud.tool", "Tool: {0}"},
            {"hud.nothingknown", "Nothing comes to mind yet.\nHold different things in your bag."},
            {"hud.dead", "You died"},
            {"hud.dead.sub", "Your things lie where you fell."},
            {"hud.respawn", "Wake up"},
            {"hud.build.hint", "[LMB] Place   [Wheel] Rotate   [RMB] Cancel"},
            {"msg.idea", "An idea comes to mind: {0}"},
            {"msg.crafted", "Made: {0}"},
            {"msg.bagfull", "Your bag is too full."},
            {"msg.tooheavy", "Too heavy to carry more."},
            {"msg.firelit", "The fire catches!"},
            {"msg.firefailed", "The wood is not hot enough yet..."},
            {"msg.fireout", "The fire has gone out."},
            {"msg.needstick", "You need a stick to spin."},
            {"msg.sick", "Your stomach turns..."},
            {"msg.drink", "Cold river water."},
            {"msg.cooked", "The meat sizzles. Cooked."},
            {"msg.spoiled", "It smells rotten."},
            {"msg.cold", "You are freezing."},
            {"msg.hungry", "You are starving."},
            {"msg.thirsty", "Your throat is dry."},
            {"msg.night", "The light is fading..."},
            {"msg.notools", "You need something sharp."},
            {"msg.blocked", "Can't place it here."},
            {"msg.spearbroke", "Your spear broke."},
            {"msg.eat", "You eat the {0}."},
            {"msg.killed", "The {0} is dead."},
            {"msg.butchered", "You cut up the {0}."},
            {"msg.neededge", "You need a sharp edge to butcher it."},
            {"msg.howl", "Somewhere in the dark, wolves howl."},
            {"msg.crafting", "Working..."},
            {"msg.respawn", "You wake up, shaking, by the river."},
            {"msg.dawn", "The sky grows pale. You lived through the night."},
            {"msg.firstnight", "Night is coming. You will need a fire."},
            {"msg.quality", "Graphics set to {0} for this computer."},
            {"name.dead", "Dead {0}"},
            {"death.Generic", "You died."},
            {"death.Animal", "Wolves brought you down."},
            {"death.Fall", "The fall was too much."},
            {"death.Starvation", "You starved."},
            {"death.Dehydration", "You died of thirst."},
            {"death.Cold", "The cold took you."},
            {"death.Poison", "Something you ate killed you."},
            {"hud.days", "Days survived: {0}"},
            {"hud.hint.start", "WASD move · Shift sprint · Ctrl sneak · E take · Tab bag · C ideas"},
            {"settings.auto", "Auto"},
            {"settings.fps", "Show FPS"},
            {"settings.renderscale", "Render scale"},
            {"settings.shadows", "Shadows"},
            {"settings.viewdistance", "View distance"},
            {"settings.grass", "Grass"},
            {"settings.adaptive", "Auto resolution (keeps 30 FPS)"},
            {"settings.on", "On"},
            {"settings.off", "Off"},
            {"vital.hunger", "Hunger"},
            {"vital.thirst", "Thirst"},
            {"vital.warmth", "Warmth"},
            {"vital.health", "Health"},
            {"vital.stamina", "Stamina"},
        };

        public static string Get(string key)
        {
            return English.TryGetValue(key, out var v) ? v : key;
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(Get(key), args);
        }
    }
}
