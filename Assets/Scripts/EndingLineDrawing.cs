using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using UnityEngine;
using UnityEngine.UI;

internal sealed class EndingLineDrawing : MaskableGraphic
{
    internal enum Subject { Lesson, Shop, Train, Hearts, Eyes, LocketHands }

    private const float StrokeWidth = 2.35f;

    private enum Part
    {
        Still, TeacherHand, StudentHand, SellerHand, Hills, Horizon,
        Customer, CustomerArm, NearLeg, FarLeg, Parcel,
        MotherArm, DaughterArm, MotherHeart, DaughterHeart, HeartThread,
        LeftIndex, LeftMiddle, LeftRing, LeftLittle, LeftThumb,
        RightIndex, RightMiddle, RightRing, RightLittle, RightThumb
    }

    private sealed class Stroke
    {
        internal Part Motion;
        internal Vector2[] Rest;
        internal Vector2[] Posed;
    }

    private readonly List<Stroke> strokes = new List<Stroke>();
    private float length;
    private float progress;
    private float eyeOpening;
    private float motionTime;
    private Subject subject;

    private Vector2 leftPort;
    private Vector2 rightPort;

    internal Vector2 Port(bool right) => right ? rightPort : leftPort;

    internal float MotionDuration => subject == Subject.Shop ? 3.7f : subject == Subject.Train ? 2.9f :
        subject == Subject.LocketHands ? 0.95f : 2.2f;

    internal void SetMotion(float elapsed)
    {
        motionTime = elapsed;
        SetVerticesDirty();
    }

    internal void SetEye(float opening, float opacity = 1f)
    {
        eyeOpening = Mathf.Clamp01(opening);
        DrawTo(opacity);
    }

    internal void Configure(Subject drawing)
    {
        subject = drawing;
        if (subject == Subject.Eyes)
        {
            leftPort = new Vector2(-199f, -12f);
            rightPort = new Vector2(199f, 7f);
            return;
        }
        if (subject == Subject.Hearts)
        {
            leftPort = ToDrawingSpace(new Vector2(34f, 237f));
            rightPort = ToDrawingSpace(new Vector2(490f, 278f));
            LoadIllustration("EndingMotherDaughter");
            return;
        }
        if (subject == Subject.LocketHands)
        {
            LoadIllustration("EndingLocketHands");
            return;
        }
        LoadIllustration("EndingLineIllustrations", drawing.ToString().ToLowerInvariant());
    }

    private void LoadIllustration(string resource, string groupId = null)
    {
        TextAsset artwork = Resources.Load<TextAsset>(resource);
        if (artwork == null)
        {
            Debug.LogError($"Missing ending illustration {resource}.", this);
            return;
        }

        XDocument svg = XDocument.Parse(artwork.text);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement group = svg.Root;
        if (groupId != null)
        {
            foreach (XElement candidate in svg.Descendants(ns + "g"))
            {
                if ((string)candidate.Attribute("id") != groupId)
                    continue;
                group = candidate;
                break;
            }
            if (group == svg.Root)
            {
                Debug.LogError($"Missing ending illustration group {groupId}.", this);
                return;
            }

            int cursor = 0;
            leftPort = ReadSvgPoint(((string)group.Attribute("data-left")).Split(' '), ref cursor);
            cursor = 0;
            rightPort = ReadSvgPoint(((string)group.Attribute("data-right")).Split(' '), ref cursor);
        }

        foreach (XElement path in group.Descendants(ns + "path"))
        {
            Part motion = IdentifyPart((string)path.Attribute("id"));
            var stroke = new List<Vector2>();
            string[] tokens = ((string)path.Attribute("d")).Split(' ');
            int index = 0;
            while (index < tokens.Length)
            {
                string command = tokens[index++];
                switch (command)
                {
                    case "M":
                        AddStroke(stroke, motion);
                        stroke.Clear();
                        stroke.Add(ReadSvgPoint(tokens, ref index));
                        break;
                    case "L":
                        stroke.Add(ReadSvgPoint(tokens, ref index));
                        break;
                    case "Q":
                    case "C":
                        Vector2 start = stroke[stroke.Count - 1];
                        Vector2 controlA = ReadSvgPoint(tokens, ref index);
                        Vector2 controlB = ReadSvgPoint(tokens, ref index);
                        Vector2 end = command == "C" ? ReadSvgPoint(tokens, ref index) : controlB;
                        for (int i = 1; i <= 12; i++)
                        {
                            float t = i / 12f;
                            Vector2 a = Vector2.Lerp(start, controlA, t);
                            Vector2 b = Vector2.Lerp(controlA, controlB, t);
                            Vector2 first = Vector2.Lerp(a, b, t);
                            if (command == "C")
                            {
                                Vector2 c = Vector2.Lerp(controlB, end, t);
                                first = Vector2.Lerp(first, Vector2.Lerp(b, c, t), t);
                            }
                            stroke.Add(first);
                        }
                        break;
                    case "Z":
                        if (stroke[stroke.Count - 1] != stroke[0])
                            stroke.Add(stroke[0]);
                        break;
                    default:
                        throw new FormatException($"Unsupported ending illustration path command {command}.");
                }
            }
            AddStroke(stroke, motion);
        }
    }

    private static Vector2 ReadSvgPoint(string[] tokens, ref int index)
    {
        float x = float.Parse(tokens[index++], CultureInfo.InvariantCulture);
        float y = float.Parse(tokens[index++], CultureInfo.InvariantCulture);
        return ToDrawingSpace(new Vector2(x, y));
    }

    private static Vector2 ToDrawingSpace(Vector2 point) => new Vector2(point.x - 260f, 160f - point.y);

    private static Part IdentifyPart(string path)
    {
        switch (path)
        {
            case "instructor-jacket":
            case "instructor-palm": return Part.TeacherHand;
            case "lesson-mother-sleeve":
            case "lesson-mother-fingers": return Part.StudentHand;
            case "shop-mother-hands": return Part.SellerHand;
            case "passing-hills": return Part.Hills;
            case "distant-horizon": return Part.Horizon;
            case "customer-reach": return Part.CustomerArm;
            case "customer-near-leg": return Part.NearLeg;
            case "customer-far-leg": return Part.FarLeg;
            case "customer-parcel": return Part.Parcel;
            case "customer-coat":
            case "customer-face":
            case "customer-hair": return Part.Customer;
            case "mother-bodice":
            case "mother-cuff": return Part.MotherArm;
            case "daughter-bodice":
            case "daughter-cuff": return Part.DaughterArm;
            case "mother-heart": return Part.MotherHeart;
            case "daughter-heart": return Part.DaughterHeart;
            case "heart-thread": return Part.HeartThread;
            case "left-finger-index": return Part.LeftIndex;
            case "left-finger-middle": return Part.LeftMiddle;
            case "left-finger-ring": return Part.LeftRing;
            case "left-finger-little": return Part.LeftLittle;
            case "left-thumb":
            case "left-thumb-nail": return Part.LeftThumb;
            case "right-finger-index": return Part.RightIndex;
            case "right-finger-middle": return Part.RightMiddle;
            case "right-finger-ring": return Part.RightRing;
            case "right-finger-little": return Part.RightLittle;
            case "right-thumb":
            case "right-thumb-nail": return Part.RightThumb;
            default: return Part.Still;
        }
    }

    private static bool AppearsAfterDrawing(Part part) => part >= Part.Customer && part <= Part.Parcel;

    private void AddStroke(List<Vector2> points, Part motion)
    {
        if (points.Count < 2)
            return;
        if (!AppearsAfterDrawing(motion))
            for (int i = 1; i < points.Count; i++)
                length += Vector2.Distance(points[i - 1], points[i]);
        strokes.Add(new Stroke
        {
            Motion = motion,
            Rest = points.ToArray(),
            Posed = motion == Part.Still ? null : new Vector2[points.Count]
        });
    }

    internal void DrawTo(float amount)
    {
        progress = Mathf.Clamp01(amount);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (progress <= 0f)
            return;
        if (subject == Subject.Eyes)
        {
            DrawEye(mesh);
            return;
        }

        float remaining = length * progress;
        foreach (Stroke stroke in strokes)
        {
            if (AppearsAfterDrawing(stroke.Motion))
            {
                if (motionTime > 0f)
                    DrawMotionStroke(mesh, stroke);
            }
            else if (progress >= 1f && motionTime > 0f && stroke.Motion != Part.Still)
                DrawMotionStroke(mesh, stroke);
            else if (progress >= 1f || remaining > 0f)
                remaining = Ink(mesh, stroke.Rest, progress >= 1f ? float.PositiveInfinity : remaining, color);
        }
    }

    private void DrawMotionStroke(VertexHelper mesh, Stroke stroke)
    {
        Part part = stroke.Motion;
        Color tint = color;
        if (AppearsAfterDrawing(part))
        {
            tint.a *= Smooth(0f, 0.44f, motionTime);
            if (part == Part.Parcel)
                tint.a *= Smooth(1.76f, 2.16f, motionTime);
        }
        else if (part == Part.HeartThread)
            tint.a *= Mathf.Lerp(1f, 0.52f, Smooth(0.3f, 2f, motionTime));
        if (tint.a <= 0f)
            return;

        for (int i = 0; i < stroke.Rest.Length; i++)
            stroke.Posed[i] = PosePoint(part, stroke.Rest[i]);
        Ink(mesh, stroke.Posed, float.PositiveInfinity, tint);
    }

    private Vector2 PosePoint(Part part, Vector2 point)
    {
        float x = point.x + 260f;
        float y = 160f - point.y;
        float time = motionTime;
        if (part >= Part.LeftIndex && part <= Part.RightThumb)
            return PoseGrip(part, point, x, y, time);
        switch (part)
        {
            case Part.TeacherHand:
            case Part.StudentHand:
                float reach = part == Part.TeacherHand ? Smooth(148f, 210f, x) : 1f - Smooth(260f, 342f, x);
                float press = Smooth(0.14f, 0.70f, time) * (1f - Smooth(0.94f, 1.82f, time));
                float depth = part == Part.TeacherHand ? 9f : 6f;
                return point + Vector2.down * (depth * reach * Smooth(178f, 196f, y) * press);
            case Part.SellerHand:
                float handoff = Smooth(1.32f, 1.86f, time) * (1f - Smooth(2.08f, 2.85f, time));
                float wrist = Smooth(117f, 143f, x) * (1f - Smooth(148f, 179f, x));
                return point + new Vector2(-26f, -6f) * (handoff * wrist);
            case Part.Hills:
            case Part.Horizon:
                float edge = x <= 169f ? Mathf.InverseLerp(51f, 169f, x) : Mathf.InverseLerp(169f, 286f, x);
                float window = Mathf.Sin(edge * Mathf.PI);
                float phase = time * 1.65f + x * 0.034f;
                float strength = Smooth(0f, 0.55f, time) * (1f - Smooth(2.35f, 2.9f, time));
                float amplitude = part == Part.Hills ? 6f : 2.8f;
                return point + new Vector2(Mathf.Sin(phase) * amplitude, Mathf.Cos(phase) * amplitude * 0.55f)
                    * (window * strength);
            case Part.Customer:
            case Part.CustomerArm:
            case Part.NearLeg:
            case Part.FarLeg:
                float walking = 1f - Smooth(0.97f, 1.35f, time);
                float step = time * 12f;
                float across = Mathf.Lerp(-123f, -5f, Smooth(0f, 1.32f, time));
                point += new Vector2(across, Mathf.Abs(Mathf.Sin(step)) * 2.8f * walking);
                if (part == Part.NearLeg || part == Part.FarLeg)
                {
                    float stride = Mathf.Sin(step) * (part == Part.NearLeg ? 1f : -1f);
                    point += new Vector2(10f * stride, Mathf.Max(0f, stride) * 5f)
                        * (Smooth(286f, 317f, y) * walking);
                }
                if (part == Part.CustomerArm)
                {
                    float offering = Smooth(1.2f, 1.85f, time) * (1f - Smooth(2.18f, 3.15f, time));
                    float carry = Smooth(2.18f, 3.15f, time);
                    point += new Vector2(-6f + 19f * offering - 13f * carry, -15f + 22f * offering - 5f * carry)
                        * Smooth(29f, 74f, x);
                }
                return point;
            case Part.Parcel:
                float received = Smooth(2.18f, 3.15f, time);
                return point + new Vector2(-36f, -22f) * received;
        }

        float mother = Smooth(0.12f, 1.70f, time);
        float daughter = Smooth(0.34f, 2.06f, time);
        Vector2 motherHeart = new Vector2(-29f, -14f) * mother;
        Vector2 daughterHeart = new Vector2(85f, -52f) * daughter;
        switch (part)
        {
            case Part.MotherArm:
                return point + new Vector2(-34f, 7f) * (mother * Smooth(110f, 222f, x) * (1f - Smooth(230f, 265f, y)));
            case Part.DaughterArm:
                return point + new Vector2(38f, 6f) * (daughter * (1f - Smooth(278f, 382f, x)) * (1f - Smooth(236f, 264f, y)));
            case Part.MotherHeart: return point + motherHeart;
            case Part.DaughterHeart: return point + daughterHeart;
            default: return point + Vector2.Lerp(motherHeart, daughterHeart, Mathf.InverseLerp(226f, 302f, x));
        }
    }

    private static Vector2 PoseGrip(Part part, Vector2 point, float x, float y, float time)
    {
        bool right = part >= Part.RightIndex;
        int finger = (int)part - (int)(right ? Part.RightIndex : Part.LeftIndex);
        float curl = Smooth(finger * 0.055f, 0.68f + finger * 0.055f, time);
        if (finger == 4)
        {
            float pad = Smooth(67f, 107f, right ? 520f - x : x) * (1f - Smooth(269f, 300f, y));
            return point + new Vector2(right ? -3f : 3f, -2f) * (curl * pad);
        }

        float tip = Smooth(135f, 177f, y);
        if (finger == 0)
            tip *= 1f - Smooth(179f, 208f, y);
        else
            tip = Smooth(121f, 149f, y) * Smooth(70f, 126f, right ? 520f - x : x);
        float inward = Mathf.Lerp(11f, 6f, finger / 3f);
        return point + new Vector2(right ? -inward : inward, -5f) * (curl * tip);
    }

    private static float Smooth(float from, float to, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

    private void DrawEye(VertexHelper mesh)
    {
        float opening = eyeOpening;
        Color white = color;
        white.a *= progress;
        const int steps = 64;
        var lids = new Vector2[opening > 0.015f ? steps * 2 + 1 : steps + 1];
        for (int i = 0; i < lids.Length; i++)
        {
            float t = (i <= steps ? i : steps * 2 - i) / (float)steps;
            lids[i] = Eyelid(t, opening, i <= steps);
        }
        Ink(mesh, lids, float.PositiveInfinity, white);
        var crease = new Vector2[33];
        for (int i = 0; i < crease.Length; i++)
        {
            float t = Mathf.Lerp(0.16f, 0.79f, i / (float)(crease.Length - 1));
            crease[i] = Eyelid(t, opening, true)
                + Vector2.up * (16f + 11f * Mathf.Sin(i * Mathf.PI / (crease.Length - 1)));
        }
        Ink(mesh, crease, float.PositiveInfinity, white);
        for (int i = 0; i < 3; i++)
        {
            Vector2 root = Eyelid(0.84f + i * 0.046f, opening, true);
            var lash = new Vector2[7];
            for (int j = 0; j < lash.Length; j++)
            {
                float t = j / (float)(lash.Length - 1);
                lash[j] = root + new Vector2(t * (16f - i * 2f),
                    t * (7f + 13f * opening) + t * t * 5f);
            }
            Ink(mesh, lash, float.PositiveInfinity, white);
        }
        if (opening <= 0.10f)
            return;
        Ink(mesh, EyeRing(49f, opening), float.PositiveInfinity, white);
        Ink(mesh, EyeRing(17f, opening), float.PositiveInfinity, white);
    }

    private static Vector2 Eyelid(float t, float opening, bool upper)
    {
        float arch = Mathf.Sin(t * Mathf.PI);
        float centerY = Mathf.Lerp(-12f, 7f, t) - 10f * arch;
        float contour = upper ? 77f + 21f * (0.5f - t) : -57f;
        return new Vector2(Mathf.Lerp(-199f, 199f, t), centerY + arch * opening * contour);
    }

    private static Vector2[] EyeRing(float radius, float opening)
    {
        var loop = new Vector2[65];
        for (int i = 0; i < loop.Length - 1; i++)
        {
            float a = i * Mathf.PI * 2f / 64f;
            loop[i] = new Vector2(11f + Mathf.Cos(a) * radius, -4f + Mathf.Sin(a) * radius * opening);
        }
        loop[loop.Length - 1] = loop[0];
        return loop;
    }

    private static float Ink(VertexHelper mesh, Vector2[] points, float remaining, Color tint)
    {
        bool closed = points[0] == points[points.Length - 1];
        for (int i = 1; i < points.Length && remaining > 0f; i++)
        {
            Vector2 a = points[i - 1], b = points[i];
            float distance = Vector2.Distance(a, b);
            if (distance < 0.001f)
                continue;
            Vector2 normal = Vector2.Perpendicular((b - a) / distance);
            Vector2 before = i > 1 ? points[i - 2] : closed ? points[points.Length - 2] : a;
            Vector2 after = i + 1 < points.Length ? points[i + 1] : closed ? points[1] : b;
            Vector2 startSide = Join(normal, a - before);
            Vector2 endSide = remaining < distance ? normal * (StrokeWidth * 0.5f) : Join(normal, after - b);
            b = Vector2.Lerp(a, b, Mathf.Min(1f, remaining / distance));
            int first = mesh.currentVertCount;
            mesh.AddVert(a - startSide, tint, Vector2.zero);
            mesh.AddVert(a + startSide, tint, Vector2.zero);
            mesh.AddVert(b + endSide, tint, Vector2.zero);
            mesh.AddVert(b - endSide, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
            remaining -= distance;
        }
        return remaining;
    }

    private static Vector2 Join(Vector2 normal, Vector2 neighbor)
    {
        Vector2 side = (normal + Vector2.Perpendicular(neighbor.normalized)).normalized;
        return side * (StrokeWidth * 0.5f / Mathf.Max(0.8f, Vector2.Dot(side, normal)));
    }
}
