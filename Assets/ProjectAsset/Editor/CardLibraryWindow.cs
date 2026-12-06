using System.Collections.Generic;
using System.Linq;
using ProjectTimeline.Timeline;
using UnityEditor;
using UnityEngine;

namespace ProjectTimeline.EditorTools
{
    /// <summary>
    /// Card Library: every CardDataBlueprint in one table (sortable, searchable, validated)
    /// with an edit panel on the right. Menu: Tools ▸ Project Timeline ▸ Card Library.
    /// </summary>
    public class CardLibraryWindow : EditorWindow
    {
        private enum OwnerFilter { All, Player, Enemy }
        private enum SortColumn { Name, Id, Owner, Cost, Speed, Retain }

        private struct Column
        {
            public string title; public float width; public SortColumn? sort;
            public Column(string t, float w, SortColumn? s = null) { title = t; width = w; sort = s; }
        }

        private static readonly Column[] Columns =
        {
            new Column("", 22),
            new Column("Name", 150, SortColumn.Name),
            new Column("ID", 44, SortColumn.Id),
            new Column("Owner", 56, SortColumn.Owner),
            new Column("Cost", 40, SortColumn.Cost),
            new Column("Speed", 62, SortColumn.Speed),
            new Column("Retain", 48, SortColumn.Retain),
            new Column("Effects", 240),
            new Column("Rules", 220),
            new Column("Description", 260),
        };

        private const float RowHeight = 20f;
        private const float MinDetailWidth = 320f;

        private List<CardDataBlueprint> cards = new List<CardDataBlueprint>();
        private string search = "";
        private OwnerFilter ownerFilter = OwnerFilter.All;
        private bool issuesOnly;
        private SortColumn sortColumn = SortColumn.Id;
        private bool sortAscending = true;

        private CardDataBlueprint selected;
        private Editor selectedEditor;
        private Vector2 tableScroll, detailScroll;
        private float detailWidth = 380f;
        private bool resizingSplit;
        private bool deleteRequested, closeRequested;

        // Simulate panel
        [SerializeField] private CardSimulation.Settings simSettings = new CardSimulation.Settings();
        [SerializeField] private bool simFoldout = true, simLogFoldout;
        private CardSimulation.Result simResult;
        private List<CardSimulation.Result> simTable;
        private Vector2 simLogScroll;

        private GUIStyle cellStyle, rowEven, rowSelected;

        [MenuItem("Tools/Project Timeline/Card Library")]
        public static void Open()
        {
            var window = GetWindow<CardLibraryWindow>();
            window.titleContent = new GUIContent("Card Library", EditorGUIUtility.IconContent("d_ScriptableObject Icon").image);
            window.minSize = new Vector2(760, 320);
            window.Show();
        }

        private void OnEnable() => Reload();
        private void OnFocus() => Reload();
        private void OnProjectChange() { Reload(); Repaint(); }
        private void OnDisable() { if (selectedEditor != null) DestroyImmediate(selectedEditor); }

        private void Reload()
        {
            cards = CardLibraryUtil.LoadAllCards();
            if (selected == null) Select(null);
        }

        private void Select(CardDataBlueprint card)
        {
            selected = card;
            if (selected != null) Editor.CreateCachedEditor(selected, null, ref selectedEditor);
            else if (selectedEditor != null) { DestroyImmediate(selectedEditor); selectedEditor = null; }
            GUI.FocusControl(null);
            Repaint();
        }

        private void InitStyles()
        {
            if (cellStyle != null) return;
            cellStyle = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip, wordWrap = false, richText = false };
            rowEven = new GUIStyle();
            rowEven.normal.background = MakeTex(new Color(0f, 0f, 0f, 0.06f));
            rowSelected = new GUIStyle();
            rowSelected.normal.background = MakeTex(new Color(0.24f, 0.48f, 0.9f, 0.35f));
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        // ── GUI ─────────────────────────────────────────────────────────

        private void OnGUI()
        {
            InitStyles();
            cards.RemoveAll(c => c == null);

            var duplicates = CardLibraryUtil.FindDuplicateIds(cards);
            var issuesByCard = cards.ToDictionary(c => c, c => CardLibraryUtil.Validate(c, duplicates));
            var visible = FilterAndSort(issuesByCard);

            DrawToolbar(issuesByCard);

            Rect body = new Rect(0, EditorStyles.toolbar.fixedHeight, position.width, position.height - EditorStyles.toolbar.fixedHeight - 18f);
            float detail = selected != null ? Mathf.Clamp(detailWidth, MinDetailWidth, body.width - 300f) : 0f;
            Rect tableRect = new Rect(body.x, body.y, body.width - detail, body.height);

            DrawTable(tableRect, visible, issuesByCard);

            if (selected != null)
            {
                Rect split = new Rect(tableRect.xMax - 2, body.y, 4, body.height);
                HandleSplit(split, body);
                DrawDetail(new Rect(tableRect.xMax + 2, body.y, detail - 2, body.height), issuesByCard);
            }

            int withIssues = issuesByCard.Count(kv => kv.Value.Count > 0);
            EditorGUI.LabelField(new Rect(4, position.height - 18f, position.width - 8, 18f),
                $"{visible.Count} shown / {cards.Count} cards   ·   {withIssues} with issues", EditorStyles.miniLabel);
        }

        private void DrawToolbar(Dictionary<CardDataBlueprint, List<string>> issuesByCard)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("+ Player Card", EditorStyles.toolbarButton, GUILayout.Width(92)))
                    Select(CardLibraryUtil.CreateCard(CharacterID.Player, cards));
                if (GUILayout.Button("+ Enemy Card", EditorStyles.toolbarButton, GUILayout.Width(92)))
                    Select(CardLibraryUtil.CreateCard(CharacterID.Enemy, cards));

                using (new EditorGUI.DisabledScope(selected == null))
                {
                    if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton, GUILayout.Width(70)))
                        Select(CardLibraryUtil.DuplicateCard(selected, cards) ?? selected);
                }

                GUILayout.Space(8);
                ownerFilter = (OwnerFilter)EditorGUILayout.EnumPopup(ownerFilter, EditorStyles.toolbarPopup, GUILayout.Width(70));
                issuesOnly = GUILayout.Toggle(issuesOnly, "⚠ Issues only", EditorStyles.toolbarButton, GUILayout.Width(92));

                GUILayout.FlexibleSpace();
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120), GUILayout.MaxWidth(260));
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(56))) Reload();
            }
        }

        private List<CardDataBlueprint> FilterAndSort(Dictionary<CardDataBlueprint, List<string>> issuesByCard)
        {
            IEnumerable<CardDataBlueprint> q = cards;

            if (ownerFilter != OwnerFilter.All)
            {
                var owner = ownerFilter == OwnerFilter.Enemy ? CharacterID.Enemy : CharacterID.Player;
                q = q.Where(c => CardLibraryUtil.OwnerOf(c) == owner);
            }
            if (issuesOnly) q = q.Where(c => issuesByCard[c].Count > 0);
            if (!string.IsNullOrWhiteSpace(search))
            {
                string s = search.Trim().ToLowerInvariant();
                q = q.Where(c =>
                    (c.cardName ?? "").ToLowerInvariant().Contains(s) ||
                    (c.cardId ?? "").ToLowerInvariant().Contains(s) ||
                    (c.cardDescription ?? "").ToLowerInvariant().Contains(s) ||
                    CardLibraryUtil.DescribeEffects(c).ToLowerInvariant().Contains(s) ||
                    CardLibraryUtil.DescribeRules(c).ToLowerInvariant().Contains(s));
            }

            System.Func<CardDataBlueprint, object> key;
            switch (sortColumn)
            {
                case SortColumn.Name: key = c => c.cardName ?? ""; break;
                case SortColumn.Owner: key = c => (int)CardLibraryUtil.OwnerOf(c); break;
                case SortColumn.Cost: key = c => c.energyCost; break;
                case SortColumn.Speed: key = c => (int)c.cardSpeed; break;
                case SortColumn.Retain: key = c => c.isRetain ? 1 : 0; break;
                default: key = c => int.TryParse(c.cardId, out int id) ? id : int.MaxValue; break;
            }
            var sorted = sortAscending ? q.OrderBy(key).ThenBy(c => c.cardName) : q.OrderByDescending(key).ThenBy(c => c.cardName);
            return sorted.ToList();
        }

        private void DrawTable(Rect rect, List<CardDataBlueprint> visible, Dictionary<CardDataBlueprint, List<string>> issuesByCard)
        {
            float lastWidth = Mathf.Max(Columns[Columns.Length - 1].width, rect.width - Columns.Take(Columns.Length - 1).Sum(c => c.width) - 16f);
            float totalWidth = Columns.Take(Columns.Length - 1).Sum(c => c.width) + lastWidth;

            // Header (scrolls horizontally with the table)
            Rect headerRect = new Rect(rect.x, rect.y, rect.width, RowHeight);
            GUI.BeginGroup(headerRect);
            float x = -tableScroll.x;
            for (int i = 0; i < Columns.Length; i++)
            {
                var col = Columns[i];
                float wdt = i == Columns.Length - 1 ? lastWidth : col.width;
                Rect r = new Rect(x, 0, wdt, RowHeight);
                string title = col.title;
                if (col.sort.HasValue && col.sort.Value == sortColumn) title += sortAscending ? " ▲" : " ▼";
                if (col.sort.HasValue)
                {
                    if (GUI.Button(r, title, EditorStyles.toolbarButton))
                    {
                        if (sortColumn == col.sort.Value) sortAscending = !sortAscending;
                        else { sortColumn = col.sort.Value; sortAscending = true; }
                    }
                }
                else GUI.Label(r, title, EditorStyles.toolbarButton);
                x += wdt;
            }
            GUI.EndGroup();

            Rect viewRect = new Rect(rect.x, rect.y + RowHeight, rect.width, rect.height - RowHeight);
            Rect content = new Rect(0, 0, totalWidth, visible.Count * RowHeight);
            tableScroll = GUI.BeginScrollView(viewRect, tableScroll, content);

            int first = Mathf.Max(0, (int)(tableScroll.y / RowHeight));
            int last = Mathf.Min(visible.Count, first + (int)(viewRect.height / RowHeight) + 2);
            for (int row = first; row < last; row++)
            {
                var card = visible[row];
                Rect rowRect = new Rect(0, row * RowHeight, totalWidth, RowHeight);

                if (Event.current.type == EventType.Repaint)
                {
                    if (card == selected) rowSelected.Draw(rowRect, false, false, false, false);
                    else if (row % 2 == 0) rowEven.Draw(rowRect, false, false, false, false);
                }

                DrawRow(rowRect, card, issuesByCard[card], lastWidth);

                if (Event.current.type == EventType.MouseDown && rowRect.Contains(Event.current.mousePosition))
                {
                    if (Event.current.clickCount == 2) { EditorGUIUtility.PingObject(card); }
                    Select(card);
                    Event.current.Use();
                }
            }

            GUI.EndScrollView();
        }

        private void DrawRow(Rect rowRect, CardDataBlueprint card, List<string> issues, float lastWidth)
        {
            float x = rowRect.x;
            string[] cells =
            {
                null,
                card.cardName,
                card.cardId,
                CardLibraryUtil.OwnerOf(card).ToString(),
                card.energyCost.ToString(),
                card.cardSpeed.ToString(),
                card.isRetain ? "✓" : "",
                CardLibraryUtil.DescribeEffects(card),
                CardLibraryUtil.DescribeRules(card),
                (card.cardDescription ?? "").Replace("\r", " ").Replace("\n", " "),
            };

            for (int i = 0; i < Columns.Length; i++)
            {
                float wdt = i == Columns.Length - 1 ? lastWidth : Columns[i].width;
                Rect r = new Rect(x + 3, rowRect.y + 1, wdt - 6, RowHeight - 2);
                if (i == 0)
                {
                    if (issues.Count > 0)
                    {
                        var icon = EditorGUIUtility.IconContent("console.warnicon.sml");
                        GUI.Label(r, new GUIContent(icon.image, string.Join("\n", issues)));
                    }
                }
                else
                {
                    GUI.Label(r, new GUIContent(cells[i], cells[i]), cellStyle);
                }
                x += wdt;
            }
        }

        private void HandleSplit(Rect split, Rect body)
        {
            EditorGUIUtility.AddCursorRect(split, MouseCursor.ResizeHorizontal);
            var e = Event.current;
            if (e.type == EventType.MouseDown && split.Contains(e.mousePosition)) { resizingSplit = true; e.Use(); }
            if (resizingSplit && e.type == EventType.MouseDrag)
            {
                detailWidth = Mathf.Clamp(body.width - e.mousePosition.x, MinDetailWidth, body.width - 300f);
                e.Use(); Repaint();
            }
            if (e.type == EventType.MouseUp) resizingSplit = false;
            EditorGUI.DrawRect(new Rect(split.x + 1, split.y, 1, split.height), new Color(0, 0, 0, 0.35f));
        }

        private void DrawDetail(Rect rect, Dictionary<CardDataBlueprint, List<string>> issuesByCard)
        {
            GUILayout.BeginArea(rect);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(string.IsNullOrEmpty(selected.cardName) ? "(no name)" : selected.cardName, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Ping", "Show in Project window"), EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(selected);
                if (GUILayout.Button(new GUIContent("Sync File Name", "Rename the asset file to the card name"), EditorStyles.toolbarButton))
                {
                    string err = CardLibraryUtil.SyncFileName(selected);
                    if (err != null) EditorUtility.DisplayDialog("Rename failed", err, "OK");
                }
                if (GUILayout.Button("Delete", EditorStyles.toolbarButton)) deleteRequested = true;
                if (GUILayout.Button("✕", EditorStyles.toolbarButton, GUILayout.Width(22))) closeRequested = true;
            }

            if (deleteRequested || closeRequested)
            {
                GUILayout.EndArea();
                var target = selected;
                bool delete = deleteRequested;
                deleteRequested = closeRequested = false;

                if (delete)
                {
                    string path = AssetDatabase.GetAssetPath(target);
                    if (!EditorUtility.DisplayDialog("Delete card", $"Move '{target.cardName}' to the trash?\n{path}", "Delete", "Cancel"))
                        return;
                    Select(null);
                    AssetDatabase.MoveAssetToTrash(path);
                    Reload();
                }
                else Select(null);

                GUIUtility.ExitGUI();
            }

            EditorGUILayout.LabelField(AssetDatabase.GetAssetPath(selected), EditorStyles.miniLabel);

            if (issuesByCard.TryGetValue(selected, out var issues) && issues.Count > 0)
                EditorGUILayout.HelpBox(string.Join("\n", issues), MessageType.Warning);

            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            if (selectedEditor != null)
            {
                EditorGUIUtility.labelWidth = Mathf.Min(150f, rect.width * 0.4f);
                selectedEditor.OnInspectorGUI();
                EditorGUIUtility.labelWidth = 0;
            }

            DrawSimulatePanel(rect.width);
            EditorGUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        // ── Simulate ────────────────────────────────────────────────────

        private void DrawSimulatePanel(float width)
        {
            EditorGUILayout.Space(10);
            var bar = EditorGUILayout.GetControlRect(false, 1);
            EditorGUI.DrawRect(bar, new Color(0, 0, 0, 0.35f));
            simFoldout = EditorGUILayout.Foldout(simFoldout, "Simulate", true, EditorStyles.foldoutHeader);
            if (!simFoldout || selected == null) return;

            // Recompute on Layout only so Layout and Repaint draw identical controls (live updates while editing)
            if (Event.current.type == EventType.Layout || simResult == null)
            {
                simResult = CardSimulation.Run(selected, simSettings);
                simTable = CardSimulation.RunAllComboPositions(selected, simSettings);
            }
            if (simResult == null) { EditorGUILayout.HelpBox("Card has no action blueprint.", MessageType.Info); return; }

            EditorGUIUtility.labelWidth = Mathf.Min(150f, width * 0.4f);
            var s = simSettings;
            string ownerName = selected.actionBlueprint.sourceId.ToString();
            string oppName = TargetRule.OpponentOf(selected.actionBlueprint.sourceId).ToString();

            EditorGUILayout.LabelField("Scenario", EditorStyles.boldLabel);
            s.comboPosition = EditorGUILayout.IntSlider(new GUIContent("Combo Position", "This card is the Nth card in a row"), s.comboPosition, 1, TimelineModel.TIMELINE_SLOTS);
            s.slot = EditorGUILayout.IntSlider("Slot", s.slot, 0, TimelineModel.TIMELINE_SLOTS - 1);
            if (CardSimulation.EffectiveSlot(s) != s.slot)
                EditorGUILayout.HelpBox($"Combo position {s.comboPosition} needs slot ≥ {s.comboPosition - 1}; using slot {CardSimulation.EffectiveSlot(s)}.", MessageType.None);
            s.opponentAttackSameSlot = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent($"{oppName} Attack (Clash)", "Damage the other side deals in the same slot. 0 = no Clash"), s.opponentAttackSameSlot));
            DrawFighter($"{ownerName} (card owner)", s.owner);
            DrawFighter(oppName, s.opponent);

            var r = simResult;
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Result", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Cost", r.finalCost == r.baseCost ? r.baseCost.ToString() : $"{r.baseCost} → {r.finalCost}");
            EditorGUILayout.LabelField("Rules met", r.rulesMet.Count == 0 ? "-" : string.Join("\n", r.rulesMet),
                EditorStyles.wordWrappedLabel);

            if (r.cancelled) EditorGUILayout.HelpBox("Card was pushed off the timeline (cancelled).", MessageType.Warning);
            foreach (var e in r.entries)
            {
                string v = e.baseValue == e.finalValue ? e.finalValue.ToString() : $"{e.baseValue} → {e.finalValue}";
                EditorGUILayout.LabelField((e.isExtra ? "+ " : "") + e.label, v);
            }
            if (!string.IsNullOrEmpty(r.clash)) EditorGUILayout.LabelField("Clash", r.clash.Replace("⚔️ [CLASH] ", ""), EditorStyles.wordWrappedLabel);

            EditorGUILayout.LabelField(ownerName, FighterDelta(r.ownerBefore, r.ownerAfter));
            EditorGUILayout.LabelField(oppName, FighterDelta(r.opponentBefore, r.opponentAfter));
            if (r.bonusDraw > 0 || r.bonusEnergy > 0)
                EditorGUILayout.LabelField("Next turn", $"draw +{r.bonusDraw}, energy +{r.bonusEnergy}");

            // Compare every combo position
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("By Combo Position", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Pos", EditorStyles.miniBoldLabel, GUILayout.Width(30));
                GUILayout.Label("Cost", EditorStyles.miniBoldLabel, GUILayout.Width(36));
                GUILayout.Label($"Dmg→{oppName}", EditorStyles.miniBoldLabel, GUILayout.Width(80));
                GUILayout.Label("Rules met", EditorStyles.miniBoldLabel);
            }
            foreach (var row in simTable)
            {
                bool current = row.comboPosition == r.comboPosition;
                var style = current ? EditorStyles.boldLabel : EditorStyles.label;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(row.comboPosition.ToString(), style, GUILayout.Width(30));
                    GUILayout.Label(row.finalCost.ToString(), style, GUILayout.Width(36));
                    GUILayout.Label(row.DamageToOpponent.ToString(), style, GUILayout.Width(80));
                    GUILayout.Label(row.rulesMet.Count == 0 ? "-" : string.Join(" | ", row.rulesMet), style);
                }
            }

            simLogFoldout = EditorGUILayout.Foldout(simLogFoldout, "Log", true);
            if (simLogFoldout)
            {
                simLogScroll = EditorGUILayout.BeginScrollView(simLogScroll, GUILayout.Height(160));
                EditorGUILayout.TextArea(string.Join("\n", r.log), EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.EndScrollView();
            }
            EditorGUIUtility.labelWidth = 0;
        }

        private static void DrawFighter(string title, CardSimulation.FighterSetup f)
        {
            EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    f.hp = Mathf.Max(1, EditorGUILayout.IntField("HP", f.hp));
                    f.shield = Mathf.Max(0, EditorGUILayout.IntField("Shield", f.shield));
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    f.weak = EditorGUILayout.ToggleLeft("Weak", f.weak, GUILayout.Width(80));
                    f.vulnerable = EditorGUILayout.ToggleLeft("Vulnerable", f.vulnerable);
                }
            }
        }

        private static string FighterDelta(CharacterData before, CharacterData after)
        {
            string hp = before.currentHp == after.currentHp ? $"HP {after.currentHp}" : $"HP {before.currentHp} → {after.currentHp}";
            string sh = before.shield == after.shield ? $"Shield {after.shield}" : $"Shield {before.shield} → {after.shield}";
            return $"{hp}   {sh}";
        }
    }
}
