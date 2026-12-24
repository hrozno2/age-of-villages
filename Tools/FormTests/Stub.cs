namespace UnityEngine { public static class Application { public static string version=>"1"; public static void OpenURL(string u){} } public static class SystemInfo{ public static string operatingSystem=>"x"; } }
namespace AgeOfVillages.View {
 public class MatchRunner { public AgeOfVillages.Sim.MatchSession Session; public AgeOfVillages.Sim.MatchLog Log; public string LogPath; public int HumanPlayer; }
 public static class MatchLogFile { public static string Folder=>"/"; }
 public static class Banners { public static void Set(int a,string b,string c,string d,string e){} public static void Clear(){} }
 public static class DefsLoader { public static AgeOfVillages.Sim.GameDefs Load()=>AgeOfVillages.Sim.Tests.TestWorld.LoadDefs(); }
}
