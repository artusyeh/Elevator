using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class DialoguePlayer : MonoBehaviour
{
    sealed class Request
    {
        public DialogueEntry entry;
        public Action finished;
        public float expires;
    }

    readonly List<Request> pending = new List<Request>();
    Request current;
    int lineIndex;
    float remaining, playbackTime;
    bool inPause, suspended, voiceWasPlaying;
    Text subtitle;
    AudioSource voice;

    public string CurrentId => current?.entry.id;
    public DialogueControls Restrictions => current?.entry.restrict ?? DialogueControls.None;
    public bool HasMandatory => current?.entry.mandatory==true || pending.Exists(request=>request.entry.mandatory);
    public bool Has(string id) => !string.IsNullOrEmpty(id) &&
        (CurrentId == id || pending.Exists(request => request.entry.id == id));

    public void Initialize(Text label)
    {
        subtitle = label;
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0;
        GameOptions.Route(voice,"Dialogue");
        var rect = subtitle.rectTransform;
        rect.anchorMin = new Vector2(.12f, .08f);
        rect.anchorMax = new Vector2(.88f, .08f);
        rect.pivot = new Vector2(.5f, 0);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0, 126);
        rect.SetAsLastSibling();
        subtitle.alignment = TextAnchor.LowerCenter;
        subtitle.fontSize = 32;
        subtitle.supportRichText = false;
        subtitle.raycastTarget = false;
        subtitle.color = GameTypography.Current != null ? GameTypography.Current.primary : Color.white;
        var outline = subtitle.GetComponent<Outline>() ?? subtitle.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, .86f);
        outline.effectDistance = new Vector2(1.3f, -1.3f);
    }

    public bool Enqueue(DialogueEntry entry, Action finished)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.lines == null ||
            !Array.Exists(entry.lines, line => line != null && !string.IsNullOrWhiteSpace(line.text)))
            return false;
        // Two sources may ask for the same line. One playback satisfies both callbacks.
        var duplicate = CurrentId == entry.id ? current : pending.Find(request => request.entry.id == entry.id);
        if (duplicate != null)
        {
            duplicate.finished += finished;
            return true;
        }
        pending.Add(new Request { entry = entry, finished = finished, expires = playbackTime + 6 });
        return true;
    }

    public void DropOptional()
    {
        pending.RemoveAll(request => !request.entry.mandatory);
        if (current != null && !current.entry.mandatory) StopCurrent();
    }

    public void Clear()
    {
        pending.Clear();
        StopCurrent();
        SetSuspended(false);
    }

    public void SetSuspended(bool value)
    {
        if (suspended == value) return;
        suspended = value;
        if (subtitle != null) subtitle.enabled = !value;
        if (voice == null) return;
        if (value)
        {
            voiceWasPlaying = voice.isPlaying;
            if (voiceWasPlaying) voice.Pause();
        }
        else if (voiceWasPlaying) voice.UnPause();
    }

    void StopCurrent()
    {
        current = null;
        if (subtitle != null) subtitle.text = "";
        if (voice != null) voice.Stop();
        voiceWasPlaying = false;
    }

    void Update()
    {
        if(subtitle==null)return;
        subtitle.fontSize=Mathf.RoundToInt(32*GameOptions.Current.subtitleSize);
        subtitle.enabled=!suspended&&(GameOptions.Current.subtitles||CurrentId=="opening");
        if(suspended)return;
        playbackTime += Time.unscaledDeltaTime;
        pending.RemoveAll(request => !request.entry.mandatory && request.expires < playbackTime);
        int next = -1;
        for (int i = 0; i < pending.Count; i++)
            if (next < 0 || pending[i].entry.priority > pending[next].entry.priority) next = i;
        if (next >= 0 && (current == null ||
            (!current.entry.mandatory && pending[next].entry.priority > current.entry.priority)))
        {
            StopCurrent();
            current = pending[next];
            pending.RemoveAt(next);
            lineIndex = -1;
            NextLine();
            return;
        }
        if (current == null) return;
        remaining -= Time.unscaledDeltaTime;
        if (remaining > 0) return;
        var line = current.entry.lines[lineIndex];
        if (!inPause && line.pauseAfter > 0)
        {
            subtitle.text = "";
            inPause = true;
            remaining = line.pauseAfter;
        }
        else NextLine();
    }

    void NextLine()
    {
        var lines = current.entry.lines;
        while (++lineIndex < lines.Length)
        {
            var line = lines[lineIndex];
            if (line == null || string.IsNullOrWhiteSpace(line.text)) continue;
            inPause = false;
            subtitle.text = string.IsNullOrWhiteSpace(line.speaker) ? line.text : line.speaker + ": " + line.text;
            remaining = line.seconds > 0 ? line.seconds : Mathf.Clamp(1 + line.text.Length / 19f, 1.6f, 8);
            if (line.voice != null)
            {
                voice.PlayOneShot(line.voice);
                remaining = Mathf.Max(remaining, line.voice.length);
            }
            return;
        }
        var finished = current.finished;
        StopCurrent();
        finished?.Invoke();
    }
}
