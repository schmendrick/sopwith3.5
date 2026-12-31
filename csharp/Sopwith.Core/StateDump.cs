// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

namespace Sopwith.Core;

/// <summary>
/// Writes the state of a game after every frame, in exactly the format of the C++ version (sopwith3/docs/replay-usage.md).
/// </summary>
public sealed class StateDump(TextWriter output)
{
    int frame;

    public void WriteSession(string name, GameMode mode, short seed) =>
        output.Write($"SESSION|schema_version=4|initial_seed={seed}|latency=1|playerindex=0" +
                     $"|gamemode={mode.ToString().ToUpperInvariant()}|session_id={name}" +
                     "|version=sopwith3-replay-v1|rules_version=2\r\n");

    public void WriteFrame(Game game)
    {
        ++frame;
        output.Write($"FRAME_BEGIN|frame_index={frame}\r\n");
        output.Write($"FRAME|frame_index={frame}|framecounter={game.FrameCounter}|randv={game.Seed}|level={game.Level}\r\n");
        output.Write($"GROUND|frame_index={frame}|ground_count={game.Ground.Length}|ground_values=");
        output.Write(string.Join(',', game.Ground));
        output.Write("\r\n");
        foreach (GameObject obj in game.Objects)
        {
            if (obj is Plane plane)
                WritePlane(plane);
            else
                WriteObject(obj);
            output.Write("\r\n");
        }
        output.Write($"FRAME_END|frame_index={frame}\r\n");
    }

    void WritePlane(Plane plane)
    {
        output.Write(plane is Playerplane ? "PLAYER" : "ENEMY");
        Field("entity_id", plane.Id);
        WriteCommon(plane, true);
        Field("ammo", plane.Ammo);
        Field("bombs", plane.Bombs);
        Field("collided", plane.Collided);
        Field("endcounter", plane.EndCounter);
        Field("endstatus", (int)plane.EndStatus);
        Field("lives", plane.Lives);
        Field("maxlives", plane.MaxLives);
        Field("plane_state", (int)plane.State);
        Field("score", plane.Score);
        Field("athome", plane.AtHome);
        Field("goinghome", plane.GoingHome);
        Field("accel", plane.Throttle);
        Field("flaps", plane.Flaps);
        Field("bomb_delay", plane.BombDelay);
        Field("collxv", plane.CollisionXv);
        Field("collyv", plane.CollisionYv);
        if (plane is Playerplane player)
            Field("keys", (int)player.Keys);
    }

    void WriteObject(GameObject obj)
    {
        output.Write("OBJECT");
        Field("entity_id", obj.Id);
        output.Write($"|object_kind={(obj is Target t ? t.Type.ToString() : obj.GetType().Name)}");
        WriteCommon(obj, obj is Target or Frag);
        if (obj is Target target)
            Field("target_state", target.Destroyed);
        if (obj is Frag frag)
            Field("fragment_type", frag.Type);
        if (obj is Ox ox)
            Field("ox_state", ox.Dead);
    }

    void WriteCommon(GameObject obj, bool withHitCounter)
    {
        Field("angle", obj.Angle);
        Field("firing", obj.Firing);
        if (withHitCounter)
            Field("hitcounter", obj.HitCounter);
        Field("inverted", obj.Inverted);
        Field("life", obj.Life);
        Field("speed", obj.Speed);
        Field("width", obj.Width);
        Field("height", obj.Height);
        Field("colour", obj.Colour);
        Field("x_frac", obj.X.Frac);
        Field("x_int", obj.X.Integer);
        Field("y_frac", obj.Y.Frac);
        Field("y_int", obj.Y.Integer);
        Field("xv_frac", obj.Xv.Frac);
        Field("xv_int", obj.Xv.Integer);
        Field("yv_frac", obj.Yv.Frac);
        Field("yv_int", obj.Yv.Integer);
    }

    void Field(string name, bool value) => Field(name, value ? 1 : 0);

    void Field(string name, int value)
    {
        output.Write('|');
        output.Write(name);
        output.Write('=');
        output.Write(value);
    }
}
