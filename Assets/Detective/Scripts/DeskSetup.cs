using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Раскладывает на столе уменьшенные копии улик текущего дела и подшивку старых газет в Деле №3.
/// </summary>
public class DeskSetup : MonoBehaviour
{
    static readonly Vector3 PadlockDeskPosition = new Vector3(-0.94f, 0.831295f, 0.96f);

    [Tooltip("Слоты улик на столе")]
    public DeskInteractable[] evidenceSlots;
    [Tooltip("Стопка прошлых номеров «Зареченской правды» (активна в Деле №3)")]
    public DeskInteractable oldNewspapersProp;
    public float targetSize = 0.44f;

    void Start()
    {
        var data = GameManager.Instance.Case;
        var slots = EnsureEnoughSlots(data.Evidence.Count);

        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (i >= data.Evidence.Count)
            {
                slot.gameObject.SetActive(false);
                continue;
            }
            slot.gameObject.SetActive(true);
            var ev = data.Evidence[i];
            slot.evidenceId = ev.id;
            slot.displayName = "Улика: " + ev.displayName;
            if (ev.id == "ev_padlock" || ev.modelId == "padlock")
            {
                Vector3 sp = slot.transform.position;
                slot.transform.position = new Vector3(PadlockDeskPosition.x, sp.y, PadlockDeskPosition.z);
            }

            if (ev.modelPrefab == null) continue;
            var clone = Instantiate(ev.modelPrefab, slot.transform);
            clone.name = "Model";
            clone.SetActive(true);
            foreach (var tr in clone.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = slot.gameObject.layer;
            foreach (var col in clone.GetComponentsInChildren<Collider>())
            {
                col.enabled = false;
                Destroy(col);
            }
            var t = clone.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.Euler(0, -14f + 10f * i, 0);
            t.localScale = Vector3.one;

            Bounds b = GetBounds(clone);
            float maxSide = Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.y, b.size.z));
            float k = targetSize / maxSide;
            t.localScale = Vector3.one * k;
            b = GetBounds(clone);
            Vector3 slotPos = slot.transform.position;
            t.position += new Vector3(slotPos.x - b.center.x, slotPos.y - b.min.y, slotPos.z - b.center.z);
            b = GetBounds(clone);

            var box = slot.GetComponent<BoxCollider>();
            if (box == null) box = slot.gameObject.AddComponent<BoxCollider>();
            box.center = b.center - slotPos;
            box.size = b.size;
            slot.RefreshBaseTransform();
        }

        SetupOldNewspapers();
    }

    List<DeskInteractable> EnsureEnoughSlots(int needed)
    {
        var list = new List<DeskInteractable>();
        if (evidenceSlots != null)
        {
            foreach (var s in evidenceSlots)
                if (s != null) list.Add(s);
        }
        if (list.Count == 0) return list;

        if (needed > list.Count)
        {
            int extra = needed - list.Count;
            for (int e = 0; e < extra; e++)
            {
                var last = list[list.Count - 1];
                var go = new GameObject("EvidenceSlot" + (list.Count + 1));
                go.layer = last.gameObject.layer;
                go.transform.SetParent(last.transform.parent, false);
                go.transform.position = list.Count == 3
                    ? new Vector3(PadlockDeskPosition.x, last.transform.position.y, PadlockDeskPosition.z)
                    : last.transform.position + new Vector3(0.56f, 0f, -0.18f);
                var item = go.AddComponent<DeskInteractable>();
                item.kind = DeskKind.Evidence;
                item.displayName = "Улика";
                item.screen = GameScreen.Desk;
                list.Add(item);
            }
            evidenceSlots = list.ToArray();
        }
        return list;
    }

    void SetupOldNewspapers()
    {
        bool isThirdCase = Progress.CaseIndex == 2;
        if (oldNewspapersProp == null)
        {
            foreach (var item in FindObjectsByType<DeskInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (item != null && item.kind == DeskKind.OldNewspapers)
                {
                    oldNewspapersProp = item;
                    break;
                }
            }
        }
        if (oldNewspapersProp == null)
        {
            var gazetGo = GameObject.Find("gazet");
            if (gazetGo != null) oldNewspapersProp = gazetGo.GetComponent<DeskInteractable>();
        }
        if (oldNewspapersProp != null)
        {
            oldNewspapersProp.gameObject.SetActive(isThirdCase);
            oldNewspapersProp.RefreshBaseTransform();
        }
    }

    static Bounds GetBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one * 0.2f);
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }
}
