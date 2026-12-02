using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One dialogue line. Fill in the background/character sprites (optional),
/// speaker name and text. Backgrounds/characters are only replaced when set.
/// </summary>
[Serializable]
public class TalkDialogueLine
{
    public Sprite background;
    public Sprite character;
    public string speakerName;
    [TextArea(2, 8)] public string dialogueText;

    [Tooltip("When checked, advancing from this line fades the character out before showing the next line.")]
    public bool fadeOutCharacterOnAdvance;

    [Tooltip("When checked, this line's character fades in before the text starts typing (only when the character was previously hidden).")]
    public bool fadeInCharacterOnShow;
}

/// <summary>
/// Dialogue content asset for TalkScene. Create via Assets > Create > Talk > Dialogue.
/// </summary>
[CreateAssetMenu(fileName = "TalkDialogue", menuName = "Talk/Dialogue")]
public class TalkDialogue : ScriptableObject
{
    public List<TalkDialogueLine> lines = new List<TalkDialogueLine>();
}
