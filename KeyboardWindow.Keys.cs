using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

// Vad som händer när du klickar på en tangent, samt ordförslagen.
partial class KeyboardWindow
{
    const string WordListFile = "words.json";

    Dictionary<string, int> words;   // ordlista: ord -> hur ofta det använts
    readonly DispatcherTimer wordSaveTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
    bool wordSaveTimerAttached;
    bool wordsDirty;
    readonly object wordWriteLock = new();
    long wordSaveVersion;

    bool WriteWordList(Dictionary<string, int> snapshot, long version)
    {
        if (wordsReadOnly) return false;
        lock (wordWriteLock)
        {
            // A newer edit or shutdown already owns the next generation.
            return version != System.Threading.Volatile.Read(ref wordSaveVersion)
                || storage.Save(WordListFile, snapshot);
        }
    }

    async Task FlushLearnedWordsAsync()
    {
        wordSaveTimer.Stop();
        if (secureMode || !wordsDirty || storage == null) return;
        wordsDirty = false;
        long version = System.Threading.Interlocked.Increment(ref wordSaveVersion);
        var snapshot = new Dictionary<string, int>(words);
        if (!await Task.Run(() => WriteWordList(snapshot, version)) && version == wordSaveVersion && IsLoaded)
        {
            wordsDirty = true;
            ShowStatusMessage("Kunde inte spara ordlistan");
        }
    }
    string currentWord = "";
    string[] suggestionCandidates = Array.Empty<string>();
    string statusMessage;
    (IntPtr Active, IntPtr Focus) wordTarget;
    DesktopWordField wordField;
    PendingWordKeys pendingWordKeys;
    Func<KeyDef, bool, bool> modifierInput = (key, up) => Native.Key(key.Scan, key.Ext, up, key.Vk);
    Func<KeyDef, bool> keyInput = key => Native.PressKey(key.Scan, key.Ext, key.Vk);

    sealed class PendingWordKeys(DesktopWordField field, int focusVersion, Task<(DesktopWordField Field, string EmailPrefix)> check)
    {
        public DesktopWordField Field { get; } = field;
        public int FocusVersion { get; } = focusVersion;
        public Task<(DesktopWordField Field, string EmailPrefix)> Check { get; } = check;
        public List<(KeyDef Key, bool Plain, string Text)> Keys { get; } = new();
    }

    bool HasWordOnStatusRow => !secureMode && statusMessage == null && currentWord.Length > 0;
    bool CanSaveCurrentWord => !wordsReadOnly && !mainWindowActionsLocked && pendingWordKeys == null
        && HasWordOnStatusRow && !words.ContainsKey(currentWord.ToLower());

    Dictionary<string, int> LoadWordList(out bool readOnly)
    {
        var savedWords = storage.LoadForEditing<Dictionary<string, int>>(WordListFile, null, out readOnly);
        if (savedWords != null) return savedWords;

        using var defaults = typeof(KeyboardWindow).Assembly.GetManifestResourceStream(WordListFile);
        return JsonSerializer.Deserialize<Dictionary<string, int>>(defaults);
    }

    void RefreshStatusText()
    {
        if (statusText == null) return;
        bool showingWord = HasWordOnStatusRow;
        if (openMenu == WordMenuIndex && (!showingWord || statusText.Text != currentWord)) CloseMenu();
        statusText.Text = showingWord ? currentWord : statusMessage ?? ProfileWarning ?? RecoveryNotice ?? "Redo";
    }

    void ShowStatusMessage(string message)
    {
        statusMessage = message;
        RefreshStatusText();
    }

    bool ReportInputResult(bool sent)
    {
        ShowStatusMessage(sent ? null : "Windows kunde inte skicka inmatningen");
        return sent;
    }

    // Anropas när en tangent klickas.
    void Press(KeyDef k)
    {
        if (startupWin != null || keyboardSettingsWin != null || themeWindow != null || dragKeySettingsWin != null) return;
        if (inputRecoveryPending || desktopSessionSuspended || (secureMode && !inputDesktopActive())) return;
        if (!secureMode && mainWindowActionsLocked && !btn[k].IsEnabled) return;
        if (emojiPickerWin?.IsVisible == true && k.Label == "Esc") { CloseEmojiPicker(); return; }
        if (EmojiSearch != null && !mainWindowActionsLocked && passwordVerification == null)
        {
            if (!k.Mod) FlashKey(k);
            RefreshKeyboardLabels();
            emojiPickerWin.HandleVirtualKey(k, KeyboardLayout.IsPrintable(k) ? btn[k].Content as string : null);
            RefreshEmojiModifiers();
            return;
        }
        bool verifyingPassword = passwordVerification != null;
        var pinWindow = verifyingPassword ? Native.WindowsHelloInputWindow() : IntPtr.Zero;
        if (verifyingPassword && (!EnteringWindowsHello || !IsPasswordPromptKey(k) || pinWindow == IntPtr.Zero)) return;
        if (SecureAttention.IsChord(k, held)) { RequestSecureAttention(); return; }
        if (!secureMode && !verifyingPassword)
        {
            var systemShortcut = SystemShortcuts.Match(k, held);
            if (systemShortcut != SystemShortcut.None) { ExecuteSystemShortcut(k, systemShortcut); return; }
        }
        // Modifier feedback follows its actual one-shot or locked state.
        if (!k.Mod) FlashKey(k);
        // Håll både tangentbordet och en öppen meny ovanpå när en tangent trycks.
        KeepSoftKeyOnTop();
        if (mouseWin != null && mouseWin.TryType(k, RequestSecureAttention)) return;
        if (emojiSettingsWin != null && !emojiSettingsWin.FocusSearchInput()) return;
        if (!verifyingPassword && wordListWin != null && !wordListWin.FocusInputFromKeyboard()) return;
        if (phoneNumberWindow != null && !phoneNumberWindow.FocusSearchInput()) return;
        if (!verifyingPassword && passwordPicker != null && !passwordPicker.FocusSearchInput()) return;
        if (profileBackupWindow != null && (!profileBackupWindow.CanType || !profileBackupWindow.FocusPasswordInput())) return;

        if (k.Mod) // första klicket aktiverar, andra låser, tredje låser upp
        {
            if (verifyingPassword && Native.ForegroundWindow != pinWindow) return;
            if (!held.Contains(k))
            {
                if (ReportInputResult(modifierInput(k, false))) held.Add(k);
            }
            else if (lockedModifiers.Add(k))
            {
                // Andra klicket låser modifieraren; den är redan nedtryckt i Windows.
            }
            else if (ReportInputResult(modifierInput(k, true)))
            {
                held.Remove(k);
                lockedModifiers.Remove(k);
            }
            UpdateKeyVisual(k);
            RefreshKeyboardLabels();
            return;
        }
        if (!secureMode) RefreshKeyboardLabels();
        bool shortcut = held.Any(m => m.Label is "Ctl" or "Alt" or "Win");
        bool plain = !shortcut && !held.Any(m => m.Label == "AltGr");
        bool printScreen = k.Label == "PrtScr";
        string keyText = !secureMode && !shortcut && KeyboardLayout.IsPrintable(k) ? btn[k].Content as string : null;
        PendingWordKeys batch = null;
        DesktopWordField target = null;
        if (pendingWordKeys is { Check.IsCompletedSuccessfully: true } ready)
            ApplyPendingWordKeys(ready, ready.Check.Result.Field);
        if (!secureMode && !safeDesktop && !mainWindowActionsLocked && !printScreen)
        {
            bool checkField = !shortcut && (currentWord.Length != 0 || pendingWordKeys != null
                || keyText is { Length: 1 } && char.IsLetter(keyText[0]));
            if (checkField)
            {
                // Recheck confirmed text fields in the background. Keep the original preflight on
                // unknown fields and on Enter, which can submit the form and move focus immediately.
                if (k.Label != "Enter" && focusedSuggestionField is { Kind: DesktopInputKind.Text } known
                    && readDesktopTypingTarget() == (known.Active, known.Focus))
                    batch = PrepareWordKeys(known);
                else
                {
                    target = readDesktopWordField();
                    if (target != null) SetFocusedSuggestionField(target);
                }
            }
        }
        if (verifyingPassword && Native.ForegroundWindow != pinWindow) return;
        bool sent = ReportInputResult(keyInput(k));
        if (sent && !secureMode && (ShowingEmailSuggestions || completedEmail.Address != null)
            && (keyText != null || k.Label is "BkSp" or "Del"))
            ScheduleDesktopTypingCheck(45);
        if (sent && !secureMode && completedPasswordField is { } filled && filled == focusedSuggestionField
            && Native.InputTarget() == (filled.Active, filled.Focus) && (keyText != null || k.Label is "BkSp" or "Del"))
            completedPasswordField = null;
        if (sent && k.Label == "Cap")
        {
            capsLockOn = !capsLockOn;
            lastSystemCapsLock = Native.CapsLockOn;
        }
        bool released = ReleaseOneShotModifiers();
        if (printScreen || mainWindowActionsLocked) return;
        if (secureMode || safeDesktop || !sent || !released) { ClearWordBuffer(); return; }
        if (batch == null)
        {
            ApplyWordKey(target, k, plain, keyText);
            return;
        }
        if (batch.Keys.Count >= 32) { ClearWordBuffer(); return; }
        batch.Keys.Add((k, plain, keyText));
        if (batch.Keys.Count == 1) _ = ReadPendingWordKeys(batch);
    }

    PendingWordKeys PrepareWordKeys(DesktopWordField field)
    {
        if (pendingWordKeys is { } pending && pending.Field == field && pending.FocusVersion == focusVersion)
            return pending;
        var check = beginDesktopWordFieldRead((field.Active, field.Focus));
        return pendingWordKeys = check == null ? null : new(field, focusVersion, check);
    }

    async Task ReadPendingWordKeys(PendingWordKeys batch)
    {
        var field = await DesktopWordFieldReader.AwaitField(batch.Check, DesktopWordFieldReader.WordCheckTimeoutMs);
        ApplyPendingWordKeys(batch, field);
    }

    void ApplyPendingWordKeys(PendingWordKeys batch, DesktopWordField field)
    {
        if (pendingWordKeys != batch) return;
        pendingWordKeys = null;
        if (desktopSessionSuspended || mainWindowActionsLocked || batch.FocusVersion != focusVersion
            || field != batch.Field || readDesktopTypingTarget() != (field.Active, field.Focus))
        {
            ClearWordBuffer();
            return;
        }
        foreach (var key in batch.Keys) ApplyWordKey(field, key.Key, key.Plain, key.Text);
    }

    void ApplyWordKey(DesktopWordField target, KeyDef key, bool plain, string text)
    {
        if (target?.Kind != DesktopInputKind.Text) { ClearWordBuffer(); return; }
        if (wordField != target) ClearWordBuffer();
        wordField = target;
        wordTarget = (target.Active, target.Focus);
        Track(key, plain, text);
    }

    // One-shot modifiers survive other modifier clicks, then release after the next regular key.
    bool ReleaseOneShotModifiers()
    {
        bool released = true;
        foreach (var m in held.Where(m => !lockedModifiers.Contains(m)).ToArray())
        {
            if (modifierInput(m, true))
            {
                held.Remove(m);
                UpdateKeyVisual(m);
            }
            else released = false;
        }
        if (!released) ReportInputResult(false);
        RefreshKeyboardLabels();
        return released;
    }

    // Följer det aktuella ordet på statusraden och i ordförslagen.
    void Track(KeyDef k, bool plain, string keyText)
    {
        if (secureMode) { ClearWordBuffer(); return; }
        if (keyText is { Length: 1 } && char.IsLetter(keyText[0])) currentWord += keyText;
        else if (plain && k.Label == "BkSp")
        {
            if (currentWord.Length > 0) currentWord = currentWord[..^1];
        }
        else if (plain && k.Label is "Space" or "Enter" or "," or ".") Commit();
        else if (k.Label != "Cap") currentWord = "";
        RefreshWordFeedback();
    }

    void Commit()
    {
        if (secureMode) { ClearWordBuffer(); return; }
        if (currentWord.Length > 1 && wordTarget.Focus != IntPtr.Zero) LearnWord(currentWord.ToLower());
        currentWord = "";
    }

    void LearnWord(string word)
    {
        if (secureMode || wordsReadOnly) return;
        int count = words.GetValueOrDefault(word);
        if (count < int.MaxValue) words[word] = count + 1;
        ScheduleLearnedWordsSave();
    }

    void ScheduleLearnedWordsSave()
    {
        if (secureMode || storage == null || !IsLoaded) return;
        wordsDirty = true;
        if (!wordSaveTimerAttached)
        {
            wordSaveTimerAttached = true;
            wordSaveTimer.Tick += async (_, _) => await FlushLearnedWordsAsync();
        }
        // Measure from the first unsaved word so continuous typing cannot defer a save indefinitely.
        if (!wordSaveTimer.IsEnabled) wordSaveTimer.Start();
    }

    async void SaveWord(string word)
    {
        if (!CanSaveCurrentWord || word != currentWord || !await WordFieldStillMatches() || !CanSaveCurrentWord) return;
        string error = AddWord(word);
        if (error != null) ShowStatusMessage(error);
    }

    string AddWord(string word)
    {
        if (secureMode) return "Ordhantering är avstängd vid inloggning.";
        if (wordsReadOnly) return ProfileWarning;
        word = word.Trim();
        if (word.Length == 0 || !word.All(char.IsLetter)) return "Skriv ett ord med enbart bokstäver.";
        string key = word.ToLower();
        if (words.ContainsKey(key)) return "Ordet finns redan i ordlistan.";

        var updated = new Dictionary<string, int>(words) { [key] = 1 };
        return UpdateWordList(updated) ? null : "Kunde inte spara ordet. Försök igen.";
    }

    string RemoveWord(string word)
    {
        if (secureMode) return "Ordhantering är avstängd vid inloggning.";
        if (wordsReadOnly) return ProfileWarning;
        var updated = new Dictionary<string, int>(words);
        if (!updated.Remove(word)) return "Ordet finns inte längre i ordlistan.";
        return UpdateWordList(updated) ? null : "Kunde inte ta bort ordet. Försök igen.";
    }

    string RenameWord(string original, string replacement)
    {
        if (secureMode) return "Ordhantering är avstängd vid inloggning.";
        if (wordsReadOnly) return ProfileWarning;
        replacement = replacement.Trim();
        if (replacement.Length == 0 || !replacement.All(char.IsLetter)) return "Skriv ett ord med enbart bokstäver.";
        if (!words.TryGetValue(original, out int frequency)) return "Ordet finns inte längre i ordlistan.";
        string key = replacement.ToLower();
        if (key == original) return null;
        if (words.ContainsKey(key)) return "Ordet finns redan i ordlistan.";

        var updated = new Dictionary<string, int>(words);
        updated.Remove(original);
        updated.Add(key, frequency);
        return UpdateWordList(updated) ? null : "Kunde inte spara ändringen. Försök igen.";
    }

    bool UpdateWordList(Dictionary<string, int> updated)
    {
        if (secureMode || wordsReadOnly) return false;
        wordSaveTimer.Stop();
        if (!WriteWordList(updated, System.Threading.Interlocked.Increment(ref wordSaveVersion)))
        {
            ScheduleLearnedWordsSave();
            return false;
        }
        wordsDirty = false;
        words = updated;
        RefreshWordFeedback();
        return true;
    }

    void ClearWordBuffer()
    {
        pendingWordKeys = null;
        currentWord = "";
        if (!secureMode) { wordField = null; wordTarget = default; }
        RefreshWordFeedback();
    }

    async Task<bool> WordFieldStillMatches()
    {
        if (wordField == null || pendingWordKeys != null) return false;
        var field = wordField;
        string word = currentWord;
        int version = focusVersion, focusEvent = typingFocusEventVersion;
        var target = (field.Active, field.Focus);
        var check = beginDesktopWordFieldRead(target);
        if (check == null) return false;
        var result = await DesktopWordFieldReader.AwaitField(check, DesktopWordFieldReader.WordCheckTimeoutMs);
        if (desktopSessionSuspended || mainWindowActionsLocked || version != focusVersion || pendingWordKeys != null
            || currentWord != word || field != wordField || desktopSessionClosing || closeConfirmed
            || focusEvent != typingFocusEventVersion || Dispatcher.HasShutdownStarted) return false;
        if (field == result && readDesktopTypingTarget() == target) return true;
        ClearWordBuffer();
        return false;
    }

    void RefreshWordFeedback()
    {
        if (secureMode) { currentWord = ""; wordTarget = default; }
        RefreshPhoneNumberKey();
        RefreshStatusText();
        string prefix = currentWord.ToLower();
        suggestionCandidates = Array.Empty<string>();
        if (ShowingEmailSuggestions)
        {
            if (completedEmail.Field != focusedSuggestionField)
                suggestionCandidates = emailSuggestions.Where(address => DesktopWordFieldReader.MatchesEmailPrefix(address, emailPrefix))
                    .Take(sugg.Length).ToArray();
        }
        else if (prefix.Length > 0 && wordTarget.Focus != IntPtr.Zero)
        {
            bool capitalized = char.IsUpper(currentWord[0]);
            suggestionCandidates = words.Where(w => w.Key.StartsWith(prefix) && w.Key != prefix)
                .OrderByDescending(w => w.Value).ThenBy(w => w.Key.Length)
                .Take(sugg.Length).Select(w => capitalized ? char.ToUpper(w.Key[0]) + w.Key[1..] : w.Key).ToArray();
        }
        bool showPasswordAction = !secureMode && cfg.SpecificSuggestionsEnabled && !mainWindowActionsLocked && focusedSuggestionField?.IsPassword == true
            && focusedSuggestionField != completedPasswordField;
        if (passwordSuggestionAction != null)
            passwordSuggestionAction.Visibility = showPasswordAction ? Visibility.Visible : Visibility.Collapsed;
        RefreshSuggestionButtons();
        RefreshOutsideClickHook();
    }

    static void SetSuggestionLabel(TextBlock label, string word, string prefix)
    {
        int highlighted = !string.IsNullOrEmpty(prefix) && prefix.Length < word.Length
            && word.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase) ? prefix.Length : 0;
        // A resize can change the row dimensions without changing the displayed
        // word. Keep the existing runs, but still update the button and dwell target.
        if (label.Text == word && (label.Tag as int? ?? 0) == highlighted) return;
        label.Tag = highlighted;
        label.Inlines.Clear();
        if (word.Length == 0) return;
        if (highlighted > 0)
        {
            label.Inlines.Add(new Run(word[..highlighted])
            {
                FontWeight = FontWeights.Bold,
                Foreground = SoftKeyKeyDesign.SlateAccentText
            });
            label.Inlines.Add(new Run(word[highlighted..]));
        }
        else
        {
            label.Text = word;
        }
    }

    void RefreshSuggestionButtons()
    {
        const double wordLineHeight = 17, wordRowHeight = 44;
        const double minWordSlotWidth = 96, minEmailSlotWidth = 170;
        bool email = ShowingEmailSuggestions;
        bool horizontal = IsHorizontalSuggestionPlacement;
        string activePrefix = email ? emailPrefix : currentWord;
        double width = suggestionViewport.ActualWidth, height = suggestionViewport.ActualHeight;
        double scale = VisualTreeHelper.GetDpi(suggestionViewport).DpiScaleY;
        var available = new Size(width, double.PositiveInfinity);
        int visibleCount = 0;
        double lastBottom = 0;

        if (horizontal)
        {
            int maxSlots = width > 0 && height > 0
                ? Math.Clamp((int)Math.Floor(width / (email ? minEmailSlotWidth : minWordSlotWidth)), 1, sugg.Length)
                : 0;
            int count = Math.Min(suggestionCandidates.Length, maxSlots);
            double slotWidth = count > 0 ? width / count : 0;
            for (int i = 0; i < sugg.Length; i++)
            {
                var button = sugg[i];
                var label = (TextBlock)button.Content;
                string word = i < count ? suggestionCandidates[i] : "";
                label.LineHeight = double.NaN;
                label.LineStackingStrategy = LineStackingStrategy.MaxHeight;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                label.TextWrapping = TextWrapping.NoWrap;
                label.TextAlignment = TextAlignment.Center;
                label.Padding = new Thickness(10, 0, 10, 0);
                label.FontSize = button.FontSize;
                SetSuggestionLabel(label, word, activePrefix);

                bool hasWord = word.Length > 0;
                if (hasWord)
                {
                    double left = Math.Round(i * slotWidth);
                    double right = Math.Round((i + 1) * slotWidth);
                    Canvas.SetLeft(button, left);
                    Canvas.SetTop(button, 0);
                    button.Width = Math.Max(0, right - left);
                    button.Height = height;
                    visibleCount++;
                }

                button.SetValue(SuggestionHorizontalProperty, true);
                button.DataContext = hasWord ? word : null;
                button.IsEnabled = hasWord && !mainWindowActionsLocked;
                button.Visibility = hasWord ? Visibility.Visible : Visibility.Collapsed;
                button.ToolTip = hasWord ? word : null;
                AutomationProperties.SetName(button, hasWord ? word : "");
                button.BorderThickness = hasWord && i < count - 1 ? new Thickness(0, 0, 1, 0) : new Thickness(0);
                RefreshButtonVisual(button, button.IsMouseOver, button.IsPressed);
            }
        }
        else
        {
            double minimumRowPixels = Math.Max(Math.Ceiling((email ? 26 : wordRowHeight) * scale),
                Math.Floor(height * scale / sugg.Length));
            double top = 0;
            bool roomLeft = width > 0 && height > 0;
            for (int i = 0; i < sugg.Length; i++)
            {
                var button = sugg[i];
                var label = (TextBlock)button.Content;
                if (top + minimumRowPixels / scale > height + 0.000001) roomLeft = false;
                string word = roomLeft && i < suggestionCandidates.Length ? suggestionCandidates[i] : "";
                label.LineHeight = email ? double.NaN : wordLineHeight;
                label.LineStackingStrategy = email ? LineStackingStrategy.MaxHeight : LineStackingStrategy.BlockLineHeight;
                label.TextTrimming = email ? TextTrimming.None : TextTrimming.CharacterEllipsis;
                label.TextWrapping = TextWrapping.Wrap;
                label.TextAlignment = TextAlignment.Left;
                label.Padding = new Thickness(11, 3, 8, 3);
                label.FontSize = button.FontSize;
                SetSuggestionLabel(label, word, activePrefix);
                if (word.Length > 0)
                {
                    double rowPixels = minimumRowPixels;
                    if (email)
                    {
                        // Measure the label itself because a collapsed button can still have an outdated layout.
                        label.Measure(available);
                        rowPixels = Math.Max(rowPixels, Math.Ceiling(label.DesiredSize.Height * scale - 0.000001));
                    }
                    double row = rowPixels / scale;
                    double bottom = top + row;
                    if (bottom <= height + 0.000001)
                    {
                        Canvas.SetLeft(button, 0);
                        Canvas.SetTop(button, top);
                        button.Width = width;
                        button.Height = row;
                        top = bottom;
                        lastBottom = bottom;
                        visibleCount++;
                    }
                    else
                    {
                        roomLeft = false;
                        word = "";
                        SetSuggestionLabel(label, "", "");
                    }
                }
                bool hasWord = word.Length > 0;
                button.SetValue(SuggestionHorizontalProperty, false);
                // Restart a dwell when a different suggestion takes over the same button.
                button.DataContext = hasWord ? word : null;
                button.IsEnabled = hasWord && !mainWindowActionsLocked;
                button.Visibility = hasWord ? Visibility.Visible : Visibility.Collapsed;
                button.ToolTip = hasWord ? word : null;
                AutomationProperties.SetName(button, hasWord ? word : "");
                button.BorderThickness = hasWord ? new Thickness(0, 0, 0, 1) : new Thickness(0);
                RefreshButtonVisual(button, button.IsMouseOver, button.IsPressed);
            }

            if (visibleCount > 0 && lastBottom >= height - 1)
                sugg[visibleCount - 1].BorderThickness = new Thickness(0);
        }

        bool hasSuggestions = !secureMode && visibleCount > 0;
        if (suggestionCard != null)
        {
            suggestionCard.Background = hasSuggestions ? SoftKeyPopupDesign.CardSurface : SoftKeyKeyDesign.EmptySuggestionFace;
            suggestionCard.BorderBrush = hasSuggestions ? SoftKeyPopupDesign.CardBorder : SoftKeyKeyDesign.EmptySuggestionBorder;
        }
        if (suggestionHeader != null)
        {
            suggestionHeader.Visibility = hasSuggestions ? Visibility.Visible : Visibility.Collapsed;
            if (hasSuggestions)
            {
                suggestionHeaderPrefix.Text = email
                    ? "E-post"
                    : string.IsNullOrWhiteSpace(currentWord) ? "Ordförslag" : $"\u201D{currentWord}\u2026\u201D";
                suggestionHeaderCount.Text = visibleCount.ToString();
            }
        }
        emptySuggestionsIcon.Visibility = !secureMode && passwordSuggestionAction?.Visibility != Visibility.Visible && visibleCount == 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    // Ett klick på ett förslag: ta bort det påbörjade ordet och skriv hela ordet + mellanslag.
    async void PickWord(int n)
    {
        if (secureMode || mainWindowActionsLocked) return;
        if (ShowingEmailSuggestions) { PickEmail(n); return; }
        if (pendingWordKeys != null || currentWord.Length == 0 || wordTarget.Focus == IntPtr.Zero
            || sugg[n].DataContext is not string w) return;
        if (lockedModifiers.Count > 0)
        {
            ShowStatusMessage("Lås upp aktiva tangenter för att välja ordförslag");
            return;
        }
        if (!ReleaseOneShotModifiers()) return;
        if (Native.ModifierDown)
        {
            ShowStatusMessage("Släpp aktiva tangenter för att välja ordförslag");
            return;
        }
        if (currentWord.Length == 0 || !await WordFieldStillMatches() || Native.ModifierDown
            || lockedModifiers.Count > 0 || !Equals(sugg[n].DataContext, w) || !Native.CanSendInput()) return;
        if (ReportInputResult(Native.ReplaceWord(currentWord.Length, w))) LearnWord(w.ToLower());
        ClearWordBuffer();
    }
}
