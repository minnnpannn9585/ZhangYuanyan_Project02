using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

[Serializable]
internal sealed class PhotoEvidence
{
    public int Level;
    public List<string> Objects = new List<string>();
    public List<string> Clues = new List<string>();
    public List<string> Details = new List<string>();

    internal const string FamilyPhoto = "Family Photograph";
    internal const string Calendar = "Calendar Note";
    internal const string Certificate = "Death Certificate";
    internal const string Newspaper = "Newspaper";
    internal const string Ledger = "Transport Ledger";
    internal const string Purse = "Cloth Coin Purse";
    internal const string Locket = "Locket";
    internal const string LocketPhotograph = "Locket Photograph";
    internal const string Ticket = "Train Ticket";
    internal const string LeftLedgerEntry = "June 14";
    internal const string RightLedgerEntry = "June 15";
    internal const string PaidMark = "Paid mark";
    internal const string CertificateBirthDate = "Date of birth";
    private const string ElectricianHandbook = "Electrician’s Handbook";
    private const int MaskSize = 96;
    private static readonly Dictionary<Texture2D, Color32[]> AlphaMasks = new Dictionary<Texture2D, Color32[]>();

    internal bool HasClue(int level, string clue) => Level == level && Clues != null && Clues.Contains(clue);

    internal void UpdateSavedObjectNames()
    {
        int oldName = Objects?.IndexOf("Hospital Workbook") ?? -1;
        if (oldName >= 0)
            Objects[oldName] = ElectricianHandbook;
    }

    internal static PhotoEvidence Identify(int level, Rect frame, List<Image> images)
    {
        var evidence = new PhotoEvidence { Level = level };
        for (int i = 0; i < images.Count; i++)
        {
            Image image = images[i];
            string sprite = image.overrideSprite.name;
            string name = ObjectName(sprite, image.name);
            if (name == null)
                continue;

            string clue = name == LocketPhotograph ? Locket : name;
            Rect art = DrawingRect(image);
            Vector4 transparent = DataUtility.GetPadding(image.overrideSprite);
            Vector2 size = image.overrideSprite.rect.size;
            Rect opaque = Rect.MinMaxRect(transparent.x / size.x, transparent.y / size.y,
                1f - transparent.z / size.x, 1f - transparent.w / size.y);
            float visible = VisibleFraction(image, art, opaque, frame, images, i, false);
            bool isClue = false;
            bool Covers(float left, float bottom, float right, float top) =>
                VisibleFraction(image, art, Rect.MinMaxRect(left, bottom, right, top), frame, images, i, true) >= 1f;
            void AddDetail(string detail)
            {
                if (!evidence.Details.Contains(detail))
                    evidence.Details.Add(detail);
            }

            switch (clue)
            {
                case FamilyPhoto:
                    isClue = !sprite.Contains("1-1") && Covers(0.35f, 0.47f, 0.44f, 0.76f);
                    break;
                case Calendar:
                    if (sprite.Contains("折叠2") || image.name.Contains("日历纸2"))
                    {
                        bool paid = Covers(0.28f, 0.477f, 0.592f, 0.552f);
                        if (paid)
                            AddDetail(PaidMark);
                        isClue = paid || Covers(0.288f, 0.486f, 0.405f, 0.551f) ||
                            Covers(0.47f, 0.481f, 0.586f, 0.543f) ||
                            Covers(0.19f, 0.678f, 0.29f, 0.727f) ||
                            Covers(0.27f, 0.618f, 0.46f, 0.663f) ||
                            Covers(0.36f, 0.408f, 0.54f, 0.468f);
                    }
                    break;
                case Certificate:
                    isClue = Covers(0.21f, 0.421f, 0.67f, 0.477f) &&
                        Covers(0.13f, 0.492f, 0.86f, 0.53f) &&
                        Covers(0.46f, 0.63f, 0.59f, 0.72f);
                    if (isClue)
                        AddDetail(CertificateBirthDate);
                    break;
                case Newspaper:
                    isClue = Covers(0.22f, 0.555f, 0.82f, 0.645f);
                    break;
                case Ledger:
                    if (sprite.Contains("摊开") || sprite.Contains("翻页") || image.name.Contains("营业册翻页"))
                    {
                        bool left = Covers(0.17f, 0.145f, 0.455f, 0.248f);
                        bool right = Covers(0.497f, 0.52f, 0.755f, 0.678f);
                        if (left)
                            AddDetail(LeftLedgerEntry);
                        if (right)
                            AddDetail(RightLedgerEntry);
                        isClue = left || right;
                    }
                    break;
                case Purse:
                    isClue = visible >= 0.35f;
                    break;
                case Locket:
                    isClue = sprite.Contains("照片反面") && Covers(0.23f, 0.13f, 0.69f, 0.33f);
                    break;
                case Ticket:
                    isClue = visible >= 0.15f;
                    break;
            }

            if ((visible >= 0.15f || isClue) && !evidence.Objects.Contains(name))
                evidence.Objects.Add(name);

            if (isClue && !evidence.Clues.Contains(clue))
                evidence.Clues.Add(clue);
        }
        return evidence;
    }

    private static float VisibleFraction(Image image, Rect art, Rect area, Rect frame,
        List<Image> images, int index, bool exactRegion)
    {
        int visible = 0;
        int samples = 0;
        int grid = exactRegion ? 3 : 9;
        for (int y = 0; y < grid; y++)
        {
            for (int x = 0; x < grid; x++)
            {
                Vector2 sample = exactRegion
                    ? new Vector2(x, y) / (grid - 1f)
                    : new Vector2(x + 0.5f, y + 0.5f) / grid;
                Vector2 uv = area.min + Vector2.Scale(area.size, sample);
                if (!exactRegion && !IsOpaque(image.overrideSprite, uv))
                    continue;

                samples++;
                Vector2 point = art.min + Vector2.Scale(art.size, uv);
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, image.rectTransform.TransformPoint(point));
                if (frame.Contains(screen) && !IsCovered(screen, images, index + 1))
                    visible++;
            }
        }
        return samples == 0 ? 0f : visible / (float)samples;
    }

    private static bool IsCovered(Vector2 screen, List<Image> images, int first)
    {
        for (int i = first; i < images.Count; i++)
        {
            Image image = images[i];
            Rect rect = DrawingRect(image);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform, screen, null, out Vector2 local) ||
                !rect.Contains(local))
                continue;

            Vector2 uv = (local - rect.min) / rect.size;
            if (IsOpaque(image.overrideSprite, uv))
                return true;
        }
        return false;
    }

    private static bool IsOpaque(Sprite sprite, Vector2 uv)
    {
        Texture2D texture = sprite.texture;
        Vector2 pixel = sprite.rect.min + Vector2.Scale(sprite.rect.size, uv);
        if (texture.isReadable)
            return texture.GetPixel(Mathf.Clamp((int)pixel.x, 0, texture.width - 1),
                Mathf.Clamp((int)pixel.y, 0, texture.height - 1)).a >= 0.65f;

        if (!AlphaMasks.TryGetValue(texture, out Color32[] mask))
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture buffer = RenderTexture.GetTemporary(MaskSize, MaskSize, 0, RenderTextureFormat.ARGB32);
            var readable = new Texture2D(MaskSize, MaskSize, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, buffer);
                RenderTexture.active = buffer;
                readable.ReadPixels(new Rect(0, 0, MaskSize, MaskSize), 0, 0);
                mask = readable.GetPixels32();
                AlphaMasks.Add(texture, mask);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
                UnityEngine.Object.Destroy(readable);
            }
        }
        int x = Mathf.Clamp((int)(pixel.x * MaskSize / texture.width), 0, MaskSize - 1);
        int y = Mathf.Clamp((int)(pixel.y * MaskSize / texture.height), 0, MaskSize - 1);
        return mask[y * MaskSize + x].a >= 166;
    }

    private static Rect DrawingRect(Image image)
    {
        Rect rect = image.GetPixelAdjustedRect();
        if (!image.preserveAspect || rect.width <= 0f || rect.height <= 0f)
            return rect;

        Vector2 art = image.overrideSprite.rect.size;
        Vector2 scaled = art * Mathf.Min(rect.width / art.x, rect.height / art.y);
        return new Rect(rect.min + Vector2.Scale(rect.size - scaled, image.rectTransform.pivot), scaled);
    }

    private static string ObjectName(string sprite, string objectName)
    {
        string name = sprite + " " + objectName;
        if (name.Contains("合照")) return FamilyPhoto;
        if (name.Contains("对讲机")) return "Walkie-Talkie";
        if (name.Contains("医院牛皮工作册")) return ElectricianHandbook;
        if (name.Contains("牛皮纸笔记本")) return "Kraft-Paper Notebook";
        if (name.Contains("毛巾") || sprite.StartsWith("Stage1Towel", StringComparison.Ordinal)) return "Towel";
        if (name.Contains("记号笔")) return "Marker";
        if (name.Contains("钳子")) return "Pliers";
        if (name.Contains("车钥匙")) return "Car Key";
        if (name.Contains("钥匙扣")) return "Key Ring";
        if (name.Contains("钥匙")) return "Keys";
        if (name.Contains("日历") || objectName == "Extracted Paper Strip") return Calendar;
        if (name.Contains("烟盒")) return "Cigarette Case";
        if (name.Contains("利群") || name.Contains("香烟")) return "Cigarette Pack";
        if (name.Contains("激光笔")) return "UV Penlight";
        if (name.Contains("水壶")) return "Water Bottle";
        if (name.Contains("一元硬币")) return "One-Yuan Coin";
        if (name.Contains("一角硬币")) return "One-Jiao Coin";
        if (name.Contains("硬币")) return "Coin";
        if (name.Contains("纸币")) return "Banknotes";
        if (name.Contains("黑皮笔记本")) return "Black Notebook";
        if (name.Contains("死亡证明")) return Certificate;
        if (name.Contains("挂号单")) return "Bank Queue Ticket";
        if (name.Contains("病例")) return "Medical Record";
        if (name.Contains("报纸")) return Newspaper;
        if (name.Contains("药瓶")) return "Medicine Bottle";
        if (name.Contains("老花镜")) return "Reading Glasses";
        if (name.Contains("营业册") || name.Contains("营收记录")) return Ledger;
        if (name.Contains("报废申请单") || name.Contains("机动车注销证明书")) return "Van Deregistration Form";
        if (name.Contains("面包车照片")) return "Van Photograph";
        if (name.Contains("耳机")) return "Earphones";
        if (name.Contains("折叠刀")) return "Folding Knife";
        if (name.Contains("无糖饮料")) return "Sugar-Free Drink";
        if (name.Contains("手套")) return "Gloves";
        if (name.Contains("槟榔")) return "Betel Nut";
        if (name.Contains("存折")) return "Bank Passbook";
        if (name.Contains("银行卡")) return "Bank Card";
        if (name.Contains("纸抽")) return "Tissue Box";
        if (name.Contains("零钱包") || name.Contains("布钱包")) return Purse;
        if (name.Contains("项链照片")) return LocketPhotograph;
        if (name.Contains("项链")) return Locket;
        if (name.Contains("车票") || sprite == "Level5SingleTrainTicket") return Ticket;
        if (name.Contains("创口贴") || objectName == "Bandage Box Flap") return "Adhesive Bandages";
        if (name.Contains("坚果")) return "Mixed Nuts";
        return null;
    }
}
