using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class FoldingKnifeClue : MonoBehaviour
{
    private static readonly Rect ClosedArt = Rect.MinMaxRect(0.435f, 0.375f, 0.885f, 0.96f);
    private static readonly Rect OpenArt = Rect.MinMaxRect(0.14f, 0.035f, 0.885f, 0.96f);
    private Image host;
    private Image artwork;
    private Image blade;
    private Sprite closed;
    private Sprite opened;
    private Sprite bladeCrop;
    private Action onOpened;
    private AudioSource toggleSound;
    private bool isOpen;
    private bool turning;

    internal void Initialize(DragFoldItem item, Sprite openSprite, Action showClue, AudioSource bladeSound)
    {
        host = item.LowerImage;
        closed = host.sprite;
        opened = openSprite;
        onOpened = showClue;
        toggleSound = bladeSound;
        float height = host.rectTransform.rect.height;
        host.rectTransform.sizeDelta = new Vector2(height * closed.rect.width / closed.rect.height, height);
        DeskPropArt.HitArea(host, ClosedArt);
        artwork = DeskPropArt.Artwork(host);
        item.SaveClue = saved => saved.step = isOpen ? 1 : 0;
        item.RestoreClue = saved => SetBladeOpen(saved.step == 1 && item.IsBelowFold);

        Rect crop = Rect.MinMaxRect(0.14f, 0.03f, 0.502f, 0.515f);
        Vector2 pin = new Vector2(0.491f, 0.508f);
        bladeCrop = DeskPropArt.Crop(opened, crop);
        blade = new GameObject("Folding Blade", typeof(Image)).GetComponent<Image>();
        blade.rectTransform.SetParent(host.rectTransform, false);
        blade.rectTransform.SetAsFirstSibling();
        blade.rectTransform.anchorMin = blade.rectTransform.anchorMax = pin;
        blade.rectTransform.pivot = (pin - crop.min) / crop.size;
        blade.rectTransform.sizeDelta = Vector2.Scale(host.rectTransform.rect.size, crop.size);
        blade.sprite = bladeCrop;
        blade.raycastTarget = false;
        blade.gameObject.SetActive(false);
        DeskPropArt.On(host, EventTriggerType.PointerClick, pointer =>
        {
            if (DeskPropArt.Left(pointer) && !pointer.dragging && !turning)
                StartCoroutine(TurnBlade(!isOpen));
        });
    }

    private IEnumerator TurnBlade(bool opening)
    {
        turning = true;
        toggleSound?.Play();
        artwork.sprite = closed;
        blade.gameObject.SetActive(true);
        const float duration = 0.26f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            blade.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-174f, 0f, opening ? t : 1f - t));
            yield return null;
        }
        blade.gameObject.SetActive(false);
        SetBladeOpen(opening);
        turning = false;
        if (opening)
            onOpened();
    }

    private void SetBladeOpen(bool open)
    {
        artwork.sprite = open ? opened : closed;
        DeskPropArt.HitArea(host, open ? OpenArt : ClosedArt);
        isOpen = open;
    }

    private void OnDisable()
    {
        if (blade != null)
            blade.gameObject.SetActive(false);
        if (artwork != null)
        {
            artwork.sprite = closed;
            DeskPropArt.HitArea(host, ClosedArt);
        }
        isOpen = turning = false;
    }

    private void OnDestroy()
    {
        if (bladeCrop != null)
            Destroy(bladeCrop);
    }
}
