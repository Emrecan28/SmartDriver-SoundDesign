using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>Reklam/izin pencereleri icin ortak arayuz yardimcilari.</summary>
public static class MonUi
{
    /// <summary>
    /// Sahnede EventSystem yoksa (or. bos bir sahnede Play'e basildiysa) olusturur; yoksa butonlara tiklanamaz.
    /// Proje sadece yeni Input System kullaniyor, bu yuzden InputSystemUIInputModule eklenir.
    /// </summary>
    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Object.DontDestroyOnLoad(go);
    }
}
