using System.Linq; using UnityEngine; using UnityEditor; using Ships; using Ships.Command; using Damage; using Unity.Collections;
public static class Motion {
  static Ship ship; static Behaviour pilot; static float t0; static int next; static string dir; static bool dead; static Vector3 last;
  // time, thrust, strafe, yaw
  static readonly float[] Shots = { .8f, 1.4f, 2f, 2.3f, 2.9f, 3.2f, 3.9f, 4.4f, 5.06f, 5.12f, 5.2f, 5.32f, 5.5f, 5.8f };
  public static string Run(string outDir) {
    dir=outDir; System.IO.Directory.CreateDirectory(dir);
    ship=Object.FindObjectsByType<Ship>(FindObjectsSortMode.None).First(s=>s.name.StartsWith("Apsis"));
    pilot=ship.GetComponentInChildren<Game.Player.PlayerFlight>(); pilot.enabled=false;
    t0=Time.time; next=0; dead=false; EditorApplication.update+=Tick; return "ok";
  }
  static void Tick() {
    if (!EditorApplication.isPlaying) { EditorApplication.update-=Tick; return; }
    var t=Time.time-t0;
    if (!dead && ship) ship.Movement.Drive(new FlightInput{ thrust=1f, strafe=t>1.7f&&t<2.5f?1f:t>2.7f&&t<3.4f?-1f:0f, yawTorque=t>3.5f&&t<4.2f?.8f:0f, keystone=t>4.25f&&t<4.35f?1f:0f });
    if (!dead && t>5f) { dead=true; Time.timeScale=1f; last=ship.transform.position; ship.Damage.TakeDamage(new DamageInfo(100000f, DamageKind.Collision, Ships.Registry.ShipId.Invalid, 0f, Vector3.zero, last)); }
    if (next<Shots.Length && t>=Shots[next]) { ScreenCapture.CaptureScreenshot(dir+"/m"+next.ToString("00")+".png"); next++; }
    if (next>=Shots.Length) EditorApplication.update-=Tick;
  }
}
