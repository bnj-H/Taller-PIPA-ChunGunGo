using TMPro;
using UnityEngine;

/// <summary>
/// Controls a physical doorway between adjacent dungeon rooms.
/// Locks during combat and opens when the room is cleared, Isaac-style.
/// Can also hold a lock banner when blocking special rooms like the Final Room.
/// </summary>
public class DungeonDoor : MonoBehaviour
{
    [SerializeField] private GameObject barrier;
    [SerializeField] private BoxCollider doorCollider;
    [SerializeField] private Renderer barrierRenderer;
    [SerializeField] private Material lockedMaterial;
    [SerializeField] private Material openMaterial;
    [SerializeField] private GameObject lockBanner;
    [SerializeField] private TextMeshPro lockBannerText;

    public bool IsLocked { get; private set; }

    public void Setup(GameObject barrierObject, BoxCollider collider, Renderer renderer, Material lockedMat, Material openMat)
    {
        barrier = barrierObject;
        doorCollider = collider;
        barrierRenderer = renderer;
        lockedMaterial = lockedMat;
        openMaterial = openMat;
        Unlock();
    }

    public void SetLockBanner(GameObject banner, TextMeshPro bannerText)
    {
        lockBanner = banner;
        lockBannerText = bannerText;
        if (lockBanner != null)
        {
            lockBanner.SetActive(IsLocked);
        }
    }

    public void UpdateLockText(string title, string subtitle)
    {
        if (lockBannerText != null)
        {
            lockBannerText.text = $"<b>{title}</b>\n<size=70%><color=#FFDD88>{subtitle}</color></size>";
        }
    }

    public void Lock()
    {
        IsLocked = true;
        if (barrier != null) barrier.SetActive(true);
        if (doorCollider != null) doorCollider.enabled = true;
        if (barrierRenderer != null && lockedMaterial != null)
            barrierRenderer.sharedMaterial = lockedMaterial;
        if (lockBanner != null)
            lockBanner.SetActive(true);
    }

    public void Unlock()
    {
        IsLocked = false;
        if (barrier != null) barrier.SetActive(false);
        if (doorCollider != null) doorCollider.enabled = false;
        if (barrierRenderer != null && openMaterial != null)
            barrierRenderer.sharedMaterial = openMaterial;
        if (lockBanner != null)
            lockBanner.SetActive(false);
    }
}
