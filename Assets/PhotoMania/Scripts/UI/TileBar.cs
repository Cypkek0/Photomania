using System;
using System.Collections.Generic;
using System.Linq;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>One filter tile: name header (drag handle), divider, interactive controls.</summary>
    public class FilterTile : MonoBehaviour
    {
        public FilterId Id;
        public RectTransform Rt;
        public Color Color;
        readonly List<TileControl> controls = new List<TileControl>();
        public Action Changed;
        public TileBar Bar;

        public int[] Values => controls.Select(c => c.Value).ToArray();

        public static FilterTile Create(TileBar bar, FilterId id, Color color, Vector2 size)
        {
            var def = Filters.Get(id);
            var panel = UIKit.Panel(bar.transform, color, "Tile_" + id, UIKit.Rounded, 8);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = size;
            var tile = panel.gameObject.AddComponent<FilterTile>();
            tile.Id = id; tile.Rt = panel; tile.Color = color; tile.Bar = bar;
            panel.gameObject.AddComponent<CanvasGroup>();

            // header = drag handle
            var header = UIKit.Rect("Header", panel);
            header.anchorMin = new Vector2(0, 1); header.anchorMax = new Vector2(1, 1); header.pivot = new Vector2(0.5f, 1);
            header.offsetMin = new Vector2(10, -58); header.offsetMax = new Vector2(-10, -6);
            var hitImg = header.gameObject.AddComponent<Image>();
            hitImg.color = new Color(1, 1, 1, 0.001f);
            var grip = UIKit.Label(header, "⠿", 26, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.5f), TextAnchor.MiddleLeft);
            grip.rectTransform.Stretch(4, 0, 0, 0);
            var name = UIKit.Label(header, def.Name, 25, UIKit.Ink);
            name.rectTransform.Stretch(26, 6, 0, 0);
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 14; name.resizeTextMaxSize = 25;
            name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate;
            var handle = header.gameObject.AddComponent<TileHandle>();
            handle.tile = tile;

            // divider (dashed crayon line)
            var divider = UIKit.Rect("Divider", panel);
            divider.anchorMin = new Vector2(0, 1); divider.anchorMax = new Vector2(1, 1); divider.pivot = new Vector2(0.5f, 1);
            divider.offsetMin = new Vector2(18, -64); divider.offsetMax = new Vector2(-18, -60);
            int dashes = 14;
            for (int i = 0; i < dashes; i++)
            {
                var d = UIKit.Img(divider, UIKit.Flat, UIKit.Ink, "Dash").rectTransform;
                d.anchorMin = new Vector2((i + 0.15f) / dashes, 0); d.anchorMax = new Vector2((i + 0.85f) / dashes, 1);
                d.offsetMin = d.offsetMax = Vector2.zero;
            }

            // controls
            var area = UIKit.Rect("Controls", panel);
            area.Stretch(16, 16, 74, 14);
            tile.BuildControls(def, area, size.y - 88);
            return tile;
        }

        void BuildControls(FilterDef def, RectTransform area, float areaHeight)
        {
            // group consecutive cycle/toggle buttons in one row
            var rows = new List<(float h, List<ControlSpec> specs)>();
            foreach (var spec in def.Controls)
            {
                bool isBtn = spec.Type == ControlType.Cycle || spec.Type == ControlType.Toggle;
                if (isBtn && rows.Count > 0 && rows[rows.Count - 1].specs[0].Type is ControlType.Cycle or ControlType.Toggle)
                { rows[rows.Count - 1].specs.Add(spec); continue; }
                float h = spec.Type switch
                {
                    ControlType.Slider => 70f,
                    ControlType.Switch => 52f,
                    ControlType.Grid => 172f,
                    ControlType.Radio => 50f,
                    _ => 96f
                };
                rows.Add((h, new List<ControlSpec> { spec }));
            }
            float rowGap = rows.Count >= 3 ? 5f : 8f;
            float total = rows.Sum(r => r.h) + (rows.Count - 1) * rowGap;
            if (total > areaHeight)
            {
                // squeeze slider/switch rows so everything stays inside the tile
                float fixedH = rows.Where(r => r.specs[0].Type != ControlType.Slider).Sum(r => r.h) + (rows.Count - 1) * rowGap;
                int sliders = rows.Count(r => r.specs[0].Type == ControlType.Slider);
                float sh = sliders > 0 ? Mathf.Max(60f, (areaHeight - fixedH) / sliders) : 70f;
                for (int i = 0; i < rows.Count; i++)
                    if (rows[i].specs[0].Type == ControlType.Slider) rows[i] = (sh, rows[i].specs);
                total = rows.Sum(r => r.h) + (rows.Count - 1) * rowGap;
            }
            float y = -(areaHeight - total) * 0.5f;
            if (y > 0) y = 0;
            foreach (var (h, specs) in rows)
            {
                if (specs.Count == 1 && specs[0].Type != ControlType.Cycle && specs[0].Type != ControlType.Toggle)
                {
                    var spec = specs[0];
                    TileControl c = spec.Type switch
                    {
                        ControlType.Slider => StepSlider.Create(area, spec, Color),
                        ControlType.Switch => FlickSwitch.Create(area, spec, Color),
                        ControlType.Grid => MaskGrid.Create(area, spec, Color),
                        ControlType.Radio => RadioRow.Create(area, spec, Color),
                        _ => null
                    };
                    var rt = (RectTransform)c.transform;
                    rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
                    rt.offsetMin = new Vector2(0, y - h); rt.offsetMax = new Vector2(0, y);
                    Hook(c);
                }
                else
                {
                    int n = specs.Count;
                    for (int i = 0; i < n; i++)
                    {
                        var c = IconButton.Create(area, specs[i], Color);
                        var rt = (RectTransform)c.transform;
                        rt.anchorMin = new Vector2((float)i / n, 1); rt.anchorMax = new Vector2((float)(i + 1) / n, 1); rt.pivot = new Vector2(0.5f, 1);
                        rt.offsetMin = new Vector2(2, y - h); rt.offsetMax = new Vector2(-2, y);
                        Hook(c);
                    }
                }
                y -= h + rowGap;
            }
        }

        void Hook(TileControl c)
        {
            controls.Add(c);
            c.Committed = _ => Changed?.Invoke();
        }

        public void SetValues(int[] values, bool animate)
        {
            for (int i = 0; i < controls.Count && i < values.Length; i++) controls[i].SetValue(values[i], animate);
        }

        public void SetInteractable(bool on)
        {
            foreach (var c in controls) c.Interactable = on;
        }
    }

    /// <summary>The name area of a tile; grabbing it drags the tile to reorder.</summary>
    public class TileHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler, IPointerUpHandler
    {
        public FilterTile tile;
        public void OnPointerDown(PointerEventData e) { if (tile.Bar.Interactable) Tween.Scale(tile.Rt, 1.04f, 0.15f, Ease.OutBack, null, true); }
        public void OnPointerUp(PointerEventData e) { if (!tile.Bar.Dragging) Tween.Scale(tile.Rt, 1f, 0.15f, Ease.OutBack, null, true); }
        public void OnBeginDrag(PointerEventData e) => tile.Bar.BeginDrag(tile, e);
        public void OnDrag(PointerEventData e) => tile.Bar.Drag(tile, e);
        public void OnEndDrag(PointerEventData e) => tile.Bar.EndDrag(tile, e);
    }

    /// <summary>Bottom bar holding up to 6 tiles in transformation order (left to right).</summary>
    public class TileBar : MonoBehaviour
    {
        public readonly List<FilterTile> Tiles = new List<FilterTile>();
        public Action Changed;          // any committed edit or reorder
        public bool Interactable = true;
        public bool Dragging { get; private set; }
        RectTransform rt;
        Vector2 dragOffset;
        const float Gap = 14f;

        public static TileBar Create(Transform parent)
        {
            var r = UIKit.Rect("TileBar", parent);
            var b = r.gameObject.AddComponent<TileBar>();
            b.rt = r;
            return b;
        }

        public Vector2 TileSize
        {
            get
            {
                float w = (rt.rect.width - Gap * (RoundGen.MaxTiles - 1)) / RoundGen.MaxTiles;
                return new Vector2(Mathf.Min(w, 340f), rt.rect.height);
            }
        }

        Vector2 SlotPos(int i, int n)
        {
            float w = TileSize.x + Gap;
            return new Vector2((i - (n - 1) * 0.5f) * w, 0);
        }

        public List<FilterStep> Chain() => Tiles.Select(t => new FilterStep(t.Id, t.Values)).ToList();
        public List<FilterId> Order() => Tiles.Select(t => t.Id).ToList();

        Color PickColor()
        {
            var used = Tiles.Select(t => t.Color).ToList();
            var free = UIKit.Pastels.Where(c => !used.Contains(c)).ToList();
            if (free.Count == 0) free = UIKit.Pastels.ToList();
            return free[UnityEngine.Random.Range(0, free.Count)];
        }

        /// <summary>Animates old tiles out, new tiles in, keeps survivors, and resets all values to defaults.</summary>
        public void SetLineup(List<FilterId> lineup, float delay = 0f)
        {
            var size = TileSize;
            var keep = new List<FilterTile>();
            foreach (var t in Tiles.ToList())
            {
                if (lineup.Contains(t.Id)) { keep.Add(t); continue; }
                // fly out
                var tile = t;
                var cg = tile.GetComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                Vector2 from = tile.Rt.anchoredPosition;
                Tween.To(tile.Rt, "out", 0.5f, Ease.InBack, k =>
                {
                    tile.Rt.anchoredPosition = from + new Vector2(0, -size.y * 1.3f * k);
                    tile.Rt.localRotation = Quaternion.Euler(0, 0, 12f * k);
                    cg.alpha = 1f - k;
                }, () => Destroy(tile.gameObject), false, delay);
            }
            Tiles.Clear();
            int n = lineup.Count;
            for (int i = 0; i < n; i++)
            {
                var id = lineup[i];
                var existing = keep.FirstOrDefault(t => t.Id == id);
                if (existing != null)
                {
                    existing.SetValues(Filters.Get(id).Defaults(), true);
                    Tiles.Add(existing);
                    Tween.Move(existing.Rt, SlotPos(i, n), 0.55f, Ease.OutBack, null, false, delay + 0.25f);
                }
                else
                {
                    var t = FilterTile.Create(this, id, PickColor(), size);
                    t.Changed = OnTileChanged;
                    t.SetInteractable(Interactable);
                    Tiles.Add(t);
                    var target = SlotPos(i, n);
                    t.Rt.anchoredPosition = target + new Vector2(0, -size.y * 1.4f);
                    t.Rt.localRotation = Quaternion.Euler(0, 0, -10f);
                    var tile = t;
                    Tween.Move(t.Rt, target, 0.7f, Ease.OutBack, null, false, delay + 0.45f + i * 0.06f);
                    Tween.To(t.Rt, "rot", 0.7f, Ease.OutBack, k => tile.Rt.localRotation = Quaternion.Euler(0, 0, Mathf.LerpUnclamped(-10f, 0f, k)), () => Sfx.Pop(), false, delay + 0.45f + i * 0.06f);
                }
            }
        }

        /// <summary>Reorders tiles to the given order and sets their values (dev cheat / tests).</summary>
        public void Apply(IList<FilterStep> chain)
        {
            var ordered = new List<FilterTile>();
            foreach (var s in chain)
            {
                var t = Tiles.FirstOrDefault(x => x.Id == s.Id);
                if (t == null) continue;
                t.SetValues(s.Values, true);
                ordered.Add(t);
            }
            ordered.AddRange(Tiles.Where(t => !ordered.Contains(t)));
            Tiles.Clear(); Tiles.AddRange(ordered);
            for (int i = 0; i < Tiles.Count; i++) Tween.Move(Tiles[i].Rt, SlotPos(i, Tiles.Count), 0.35f, Ease.OutBack, null, true);
            Changed?.Invoke();
        }

        public void ClearAll()
        {
            foreach (var t in Tiles) Destroy(t.gameObject);
            Tiles.Clear();
        }

        public void SetInteractable(bool on)
        {
            Interactable = on;
            foreach (var t in Tiles) t.SetInteractable(on);
        }

        void OnTileChanged() { if (Interactable) Changed?.Invoke(); }

        // ---- drag & drop reorder ----
        List<FilterId> orderAtDragStart;

        public void BeginDrag(FilterTile tile, PointerEventData e)
        {
            if (!Interactable) return;
            Dragging = true;
            orderAtDragStart = Order();
            tile.Rt.SetAsLastSibling();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp);
            dragOffset = tile.Rt.anchoredPosition - lp;
            Tween.Kill(tile.Rt, "move");
            Tween.Scale(tile.Rt, 1.07f, 0.15f, Ease.OutBack, null, true);
            Sfx.Pop();
        }

        public void Drag(FilterTile tile, PointerEventData e)
        {
            if (!Dragging) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp);
            var p = lp + dragOffset;
            p.y = Mathf.Clamp(p.y, -30f, 60f);
            tile.Rt.anchoredPosition = p;
            tile.Rt.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(-e.delta.x * 0.4f, -8f, 8f));
            // where should it sit?
            int n = Tiles.Count;
            float w = TileSize.x + Gap;
            int slot = Mathf.Clamp(Mathf.RoundToInt(p.x / w + (n - 1) * 0.5f), 0, n - 1);
            int cur = Tiles.IndexOf(tile);
            if (slot != cur)
            {
                Tiles.RemoveAt(cur);
                Tiles.Insert(slot, tile);
                for (int i = 0; i < n; i++)
                    if (Tiles[i] != tile) Tween.Move(Tiles[i].Rt, SlotPos(i, n), 0.25f, Ease.OutCubic, null, true);
                Sfx.Tick();
            }
        }

        public void EndDrag(FilterTile tile, PointerEventData e)
        {
            if (!Dragging) return;
            Dragging = false;
            int n = Tiles.Count;
            Tween.Move(tile.Rt, SlotPos(Tiles.IndexOf(tile), n), 0.3f, Ease.OutBack, null, true);
            Tween.Scale(tile.Rt, 1f, 0.2f, Ease.OutBack, null, true);
            Tween.To(tile.Rt, "rot", 0.2f, Ease.OutCubic, k => tile.Rt.localRotation = Quaternion.Slerp(tile.Rt.localRotation, Quaternion.identity, k), null, true);
            if (!Order().SequenceEqual(orderAtDragStart) && Interactable) Changed?.Invoke();
        }
    }
}
