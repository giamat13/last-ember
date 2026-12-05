var C = typeof(LastEmber.Net.Cloud); string log = "";
string mail = "letest" + System.DateTime.UtcNow.Ticks % 100000 + "@example.com";
try { await LastEmber.Net.Cloud.SignIn(mail, "x"); } catch (LastEmber.Net.CloudException e) { log += "badlogin=" + e.Code + "; "; }
await LastEmber.Net.Cloud.SignUp(mail, "test123456"); log += "signed=" + LastEmber.Net.Cloud.SignedIn + "; ";
await LastEmber.Net.Cloud.SetUserName("Tester_" + System.DateTime.UtcNow.Second); log += "name=" + LastEmber.Net.Cloud.UserName + "; ";
try { await LastEmber.Net.Cloud.SetUserName("a b"); } catch (LastEmber.Net.CloudException e) { log += "invalid=" + e.Code + "; "; }
var uid = await LastEmber.Net.Cloud.UidOfToken(await LastEmber.Net.Cloud.Token()); log += "lookup=" + (uid == LastEmber.Net.Cloud.Uid) + "; ";
try { await LastEmber.Net.Cloud.Set("users/someoneelse", new System.Collections.Generic.Dictionary<string, object>{{"name","x"}}); } catch (LastEmber.Net.CloudException e) { log += "otheruser=" + e.Code + "; "; }
await LastEmber.Net.Cloud.Delete("names/" + LastEmber.Net.Cloud.UserName.ToLowerInvariant());
log += "user=" + LastEmber.Net.Cloud.Str(await LastEmber.Net.Cloud.Get("users/" + uid), "display");
return log;
