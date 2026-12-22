using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Coophead.Transport;

namespace Coophead
{
    internal static class MapUiSynchronizer
    {
        private static readonly string[] NoChoices = new string[0];
        private static readonly Encoding LenientUtf8 =
            new UTF8Encoding(false, false);

        private static readonly FieldInfo StartUiLevelField =
            AccessTools.Field(typeof(AbstractMapSceneStartUI), "level");
        private static readonly FieldInfo StartUiPlayerField =
            AccessTools.Field(typeof(AbstractMapSceneStartUI), "player");
        private static readonly FieldInfo StartUiLoadEventField =
            AccessTools.Field(typeof(AbstractMapSceneStartUI), "OnLoadLevelEvent");
        private static readonly FieldInfo StartUiBackEventField =
            AccessTools.Field(typeof(AbstractMapSceneStartUI), "OnBackEvent");
        private static readonly FieldInfo StartUiStateField =
            AccessTools.Field(typeof(AbstractMapSceneStartUI),
                "<CurrentState>k__BackingField");

        private static readonly FieldInfo DifficultyOptionsField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "options");
        private static readonly FieldInfo DifficultyIndexField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "index");
        private static readonly FieldInfo DifficultyCursorField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "cursor");
        private static readonly FieldInfo DifficultyTextsField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "difficulyTexts");
        private static readonly FieldInfo DifficultySelectedColorField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "selectedColor");
        private static readonly FieldInfo DifficultyUnselectedColorField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "unselectedColor");
        private static readonly FieldInfo DifficultyEasyField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "easy");
        private static readonly FieldInfo DifficultyNormalField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "normal");
        private static readonly FieldInfo DifficultyHardField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "hard");
        private static readonly FieldInfo DifficultyNormalSeparatorField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "normalSeparator");
        private static readonly FieldInfo DifficultyHardSeparatorField =
            AccessTools.Field(typeof(MapDifficultySelectStartUI), "hardSeparator");
        private static readonly FieldInfo PauseCanvasField =
            AccessTools.Field(typeof(AbstractPauseGUI), "canvasGroup");
        private static readonly FieldInfo PauseStateField =
            AccessTools.Field(typeof(AbstractPauseGUI),
                "<state>k__BackingField");
        private static readonly FieldInfo PauseSelectionField =
            AccessTools.Field(typeof(LevelPauseGUI), "_selection");
        private static readonly MethodInfo PauseShowImmediateMethod =
            AccessTools.Method(typeof(AbstractPauseGUI), "ShowImmediate");
        private static readonly MethodInfo PauseHideImmediateMethod =
            AccessTools.Method(typeof(AbstractPauseGUI), "HideImmediate");
        private static readonly MethodInfo PauseUpdateSelectionMethod =
            AccessTools.Method(typeof(LevelPauseGUI), "UpdateSelection");

        private static readonly FieldInfo SpeechDataField =
            AccessTools.Field(typeof(SpeechBubble), "data");
        private static readonly FieldInfo SpeechDisplayStateField =
            AccessTools.Field(typeof(SpeechBubble),
                "<displayState>k__BackingField");
        private static readonly FieldInfo SpeechBasePositionField =
            AccessTools.Field(typeof(SpeechBubble), "basePosition");
        private static readonly FieldInfo SpeechPanPositionField =
            AccessTools.Field(typeof(SpeechBubble), "panPosition");
        private static readonly FieldInfo SpeechMaxLinesField =
            AccessTools.Field(typeof(SpeechBubble), "maxLines");
        private static readonly FieldInfo SpeechTailOnLeftField =
            AccessTools.Field(typeof(SpeechBubble), "tailOnTheLeft");
        private static readonly FieldInfo SpeechExpandRightField =
            AccessTools.Field(typeof(SpeechBubble), "expandOnTheRight");
        private static readonly FieldInfo SpeechHideTailField =
            AccessTools.Field(typeof(SpeechBubble), "hideTail");
        private static readonly FieldInfo SpeechWaitingField =
            AccessTools.Field(typeof(SpeechBubble), "waiting");
        private static readonly FieldInfo SpeechWaitForFadeField =
            AccessTools.Field(typeof(SpeechBubble), "waitForFade");
        private static readonly FieldInfo SpeechPreventQuitField =
            AccessTools.Field(typeof(SpeechBubble), "preventQuit");
        private static readonly FieldInfo SpeechHideOptionsField =
            AccessTools.Field(typeof(SpeechBubble), "hideOptionBitmask");
        private static readonly FieldInfo SpeechChoiceIndexField =
            AccessTools.Field(typeof(SpeechBubble), "currentChoiceIndex");
        private static readonly FieldInfo SpeechShowCoroutineField =
            AccessTools.Field(typeof(SpeechBubble), "showCoroutine");
        private static readonly FieldInfo SpeechCursorRootField =
            AccessTools.Field(typeof(SpeechBubble), "cursorRoot");
        private static readonly FieldInfo SpeechCursorField =
            AccessTools.Field(typeof(SpeechBubble), "cursor");
        private static readonly MethodInfo SpeechGetCursorPositionMethod =
            AccessTools.Method(typeof(SpeechBubble), "getCursorPos",
                new[] { typeof(int), typeof(int) });

        private static readonly FieldInfo[] ConfirmCoinFields =
        {
            AccessTools.Field(typeof(MapConfirmStartUI), "Coin1"),
            AccessTools.Field(typeof(MapConfirmStartUI), "Coin2"),
            AccessTools.Field(typeof(MapConfirmStartUI), "Coin3"),
            AccessTools.Field(typeof(MapConfirmStartUI), "Coin4"),
            AccessTools.Field(typeof(MapConfirmStartUI), "Coin5"),
        };

        private static readonly FieldInfo[] ConfirmEmptyCoinFields =
        {
            AccessTools.Field(typeof(MapConfirmStartUI), "EmptyCoin1"),
            AccessTools.Field(typeof(MapConfirmStartUI), "EmptyCoin2"),
            AccessTools.Field(typeof(MapConfirmStartUI), "EmptyCoin3"),
            AccessTools.Field(typeof(MapConfirmStartUI), "EmptyCoin4"),
            AccessTools.Field(typeof(MapConfirmStartUI), "EmptyCoin5"),
        };

        private static UiStateSnapshot lastSent;
        private static bool hasLastSent;
        private static UiStateSnapshot pendingIncoming;
        private static bool hasPendingIncoming;
        private static uint lastIncomingSequence;
        private static bool hasIncomingSequence;
        private static uint remoteStateNonce;
        private static readonly HashSet<uint> retiredStateNonces =
            new HashSet<uint>();

        private static UiStateKind clientKind;
        private static bool clientOpen;
        private static bool applyingClientState;
        private static int clientDialogueSubject = int.MinValue;
        private static int clientDialogueStep = int.MinValue;
        private static string clientDialogueText = string.Empty;
        private static uint clientDialogueMask;
        private static string[] clientDialogueChoices = NoChoices;
        private static int desiredDialogueSelection = -1;
        private static int visibleDialogueChoiceCount;
        private static bool desiredDialogueWaiting;
        private static uint dialogueVisualGeneration;
        private static Coroutine dialogueFlagCleanup;
        private static LevelPauseGUI cachedPauseGui;
        private static bool applyFailureReported;

        internal static bool ClientModalVisible =>
            RemoteInputLab.IsClientSession && clientOpen &&
            clientKind != UiStateKind.None;

        internal static bool HostModalVisible =>
            RemoteInputLab.IsHostSession && hasLastSent &&
            (lastSent.Flags & UiStateFlags.Open) != 0;

        internal static bool ClientMirroredPauseActive =>
            ClientModalVisible && clientKind == UiStateKind.Pause;

        internal static bool ApplyingClientState => applyingClientState;

        internal static bool ShouldSuppressClientSpeechBubble(
            SpeechBubble bubble)
        {
            return RemoteInputLab.IsClientSession && clientOpen &&
                clientKind == UiStateKind.Dialogue && bubble != null &&
                object.ReferenceEquals(bubble, SpeechBubble.Instance);
        }

        internal static bool ShouldBlockClientAuthorityActivation =>
            RemoteInputLab.IsClientSession && RemoteInputLab.IsConnected;

        internal static bool BeginClientSpeechCoroutineStep(
            SpeechBubble bubble)
        {
            if (!ShouldSuppressClientSpeechBubble(bubble) ||
                visibleDialogueChoiceCount <= 0)
                return false;
            // show_cr lee arriba/abajo dentro de la propia corrutina. waiting
            // hace que salte esa rama sin impedir el montaje/fade visual.
            SetField(SpeechWaitingField, bubble, true);
            return true;
        }

        internal static void EndClientSpeechCoroutineStep(bool neutralized)
        {
            if (neutralized)
                MaintainClientDialogue();
        }

        internal static void Reset()
        {
            CloseClientModal();
            RemoteInputLab.SetMirroredUiPause(false);
            lastSent = default(UiStateSnapshot);
            hasLastSent = false;
            pendingIncoming = default(UiStateSnapshot);
            hasPendingIncoming = false;
            lastIncomingSequence = 0;
            hasIncomingSequence = false;
            remoteStateNonce = 0;
            retiredStateNonces.Clear();
            cachedPauseGui = null;
            applyFailureReported = false;
        }

        internal static void OnSceneLoaded()
        {
            CloseClientModal();
            RemoteInputLab.SetMirroredUiPause(false);
            hasLastSent = false;
            cachedPauseGui = null;
            applyFailureReported = false;
            // El snapshot puede haber llegado antes que SceneManager. Se conserva
            // pendingIncoming y se aplicará cuando sceneEpoch/hash coincidan.
        }

        internal static void CaptureAndSend(IInputFrameTransport transport,
            uint stateNonce, uint sceneEpoch, bool force)
        {
            if (!RemoteInputLab.IsHostSession || transport == null ||
                !transport.IsConnected || stateNonce == 0)
                return;

            var state = CaptureSemanticState(stateNonce, sceneEpoch);
            NormalizeForTransport(ref state);
            if (!force && hasLastSent && state.SameAs(lastSent))
                return;

            transport.SendUiState(state);
            lastSent = CloneState(state);
            hasLastSent = true;
        }

        internal static void ProcessIncoming(IInputFrameTransport transport,
            uint sceneEpoch)
        {
            if (!RemoteInputLab.IsClientSession || transport == null)
                return;

            UiStateSnapshot state;
            while (transport.TryReceiveUiState(out state))
            {
                if (!AcceptIncomingState(state))
                    continue;
                pendingIncoming = CloneState(state);
                hasPendingIncoming = true;
            }

            if (hasPendingIncoming && StateMatchesCurrentScene(
                pendingIncoming, sceneEpoch))
            {
                try
                {
                    if (ApplyClientState(pendingIncoming))
                    {
                        hasPendingIncoming = false;
                        applyFailureReported = false;
                    }
                }
                catch (Exception ex)
                {
                    if (!applyFailureReported)
                    {
                        applyFailureReported = true;
                        Plugin.Log.LogWarning("[UiSync] No se pudo aplicar la UI " +
                            "autoritativa: " + ex.Message);
                    }
                }
            }

            MaintainClientDialogue();
        }

        private static UiStateSnapshot CaptureSemanticState(uint stateNonce,
            uint sceneEpoch)
        {
            var state = NewState(stateNonce, sceneEpoch);

            var pause = FindPauseGui();
            if (PauseIsVisible(pause))
            {
                state.Kind = UiStateKind.Pause;
                state.Flags = UiStateFlags.Open | UiStateFlags.HasSelection;
                state.Variant = (byte)pause.state;
                state.Selection = (short)GetField(PauseSelectionField,
                    pause, 0);
                return state;
            }

            var bubble = SpeechBubble.Instance;
            if (bubble != null && bubble.displayState !=
                SpeechBubble.DisplayState.Hidden)
            {
                CaptureDialogue(bubble, ref state);
                return state;
            }

            if (CaptureStartUi(MapDifficultySelectStartUI.Current,
                UiStateKind.MapDifficulty, ref state))
            {
                state.Flags |= UiStateFlags.HasSelection;
                state.Selection = (short)(int)Level.CurrentMode;
                state.AuxMask = CaptureDifficultyMask(
                    MapDifficultySelectStartUI.Current);
                return state;
            }

            if (CaptureStartUi(MapConfirmStartUI.Current,
                UiStateKind.MapConfirm, ref state))
            {
                state.AuxMask = CaptureCoinMask(MapConfirmStartUI.Current);
                return state;
            }

            CaptureStartUi(MapBasicStartUI.Current, UiStateKind.MapBasic,
                ref state);
            return state;
        }

        private static UiStateSnapshot NewState(uint stateNonce,
            uint sceneEpoch)
        {
            return new UiStateSnapshot
            {
                StateSessionNonce = stateNonce,
                SceneEpoch = sceneEpoch,
                SceneHash = SceneIdentityHash.Compute(
                    SceneManager.GetActiveScene().name),
                Kind = UiStateKind.None,
                Flags = UiStateFlags.None,
                Owner = byte.MaxValue,
                Selection = -1,
                MaxLines = -1,
                Text = string.Empty,
                Choices = NoChoices,
            };
        }

        private static bool CaptureStartUi(AbstractMapSceneStartUI ui,
            UiStateKind kind, ref UiStateSnapshot state)
        {
            if (ui == null || ui.CurrentState ==
                AbstractMapSceneStartUI.State.Inactive)
                return false;

            state.Kind = kind;
            state.Flags = UiStateFlags.Open;
            if (ui.CurrentState == AbstractMapSceneStartUI.State.Loading)
                state.Flags |= UiStateFlags.Loading;
            state.Variant = (byte)ui.CurrentState;
            state.Owner = CaptureUiOwner(ui);
            state.Text = GetField(StartUiLevelField, ui, string.Empty) ??
                string.Empty;
            return true;
        }

        private static byte CaptureUiOwner(AbstractMapSceneStartUI ui)
        {
            var uiPlayer = StartUiPlayerField == null ? null :
                StartUiPlayerField.GetValue(ui);
            try
            {
                var players = Map.Current == null ? null :
                    Map.Current.players;
                if (players != null)
                {
                    for (var i = 0; i < players.Length; i++)
                    {
                        var player = players[i];
                        if (player != null && player.input != null &&
                            object.ReferenceEquals(uiPlayer,
                                player.input.actions))
                            return (byte)player.id;
                    }
                }
            }
            catch { }
            return byte.MaxValue;
        }

        private static uint CaptureDifficultyMask(
            MapDifficultySelectStartUI ui)
        {
            uint mask = 0;
            var options = DifficultyOptionsField == null ? null :
                DifficultyOptionsField.GetValue(ui) as Level.Mode[];
            if (options != null)
            {
                for (var i = 0; i < options.Length; i++)
                {
                    var value = (int)options[i];
                    if (value >= 0 && value <= 2)
                        mask |= 1u << value;
                }
            }
            if (mask == 0)
                mask = 1u << (int)Level.CurrentMode;
            return mask;
        }

        private static uint CaptureCoinMask(MapConfirmStartUI ui)
        {
            uint mask = 0;
            for (var i = 0; i < ConfirmCoinFields.Length; i++)
            {
                var image = GetBehaviour(ConfirmCoinFields[i], ui);
                if (image != null && image.enabled)
                    mask |= 1u << i;
            }
            return mask;
        }

        private static void CaptureDialogue(SpeechBubble bubble,
            ref UiStateSnapshot state)
        {
            state.Kind = UiStateKind.Dialogue;
            state.Flags = UiStateFlags.Open;
            state.Variant = (byte)bubble.displayState;

            var data = SpeechDataField == null ? default(DialoguerTextData) :
                (DialoguerTextData)SpeechDataField.GetValue(bubble);
            state.SubjectId = data.dialogueID;
            state.StepId = data.nodeID;
            try
            {
                state.Text = data.text ?? string.Empty;
            }
            catch
            {
                state.Text = data.rawText ?? string.Empty;
            }
            state.Choices = data.choices == null ? NoChoices :
                (string[])data.choices.Clone();

            var waiting = GetField(SpeechWaitingField, bubble, false);
            if (waiting)
                state.Flags |= UiStateFlags.Waiting;
            var hideMask = unchecked((uint)GetField(
                SpeechHideOptionsField, bubble, 0));
            state.AuxMask = hideMask;
            if (VisibleChoiceCount(state.Choices, hideMask) > 0)
                state.Flags |= UiStateFlags.HasSelection;
            state.Selection = (short)GetField(
                SpeechChoiceIndexField, bubble, -1);

            var basePosition = GetField(SpeechBasePositionField, bubble,
                Vector2.zero);
            var panPosition = GetField(SpeechPanPositionField, bubble,
                Vector2.zero);
            state.BaseX = basePosition.x;
            state.BaseY = basePosition.y;
            state.PanX = panPosition.x;
            state.PanY = panPosition.y;
            state.MaxLines = (short)Mathf.Clamp(GetField(
                SpeechMaxLinesField, bubble, -1), short.MinValue,
                short.MaxValue);
            if (GetField(SpeechTailOnLeftField, bubble, false))
                state.Flags |= UiStateFlags.TailOnLeft;
            if (GetField(SpeechExpandRightField, bubble, false))
                state.Flags |= UiStateFlags.ExpandRight;
            if (GetField(SpeechHideTailField, bubble, false))
                state.Flags |= UiStateFlags.HideTail;
        }

        private static bool AcceptIncomingState(UiStateSnapshot state)
        {
            if (state.Sequence == 0 || state.StateSessionNonce == 0 ||
                !Enum.IsDefined(typeof(UiStateKind), state.Kind))
                return false;

            if (remoteStateNonce != state.StateSessionNonce)
            {
                if (retiredStateNonces.Contains(state.StateSessionNonce))
                    return false;
                if (remoteStateNonce != 0)
                    retiredStateNonces.Add(remoteStateNonce);
                remoteStateNonce = state.StateSessionNonce;
                lastIncomingSequence = 0;
                hasIncomingSequence = false;
                CloseClientModal();
            }

            if (hasIncomingSequence && !IsNewerSequence(
                state.Sequence, lastIncomingSequence))
                return false;
            lastIncomingSequence = state.Sequence;
            hasIncomingSequence = true;
            return true;
        }

        private static bool StateMatchesCurrentScene(UiStateSnapshot state,
            uint sceneEpoch)
        {
            if (state.SceneEpoch != sceneEpoch)
                return false;
            return state.SceneHash == SceneIdentityHash.Compute(
                SceneManager.GetActiveScene().name);
        }

        private static bool ApplyClientState(UiStateSnapshot state)
        {
            var open = state.Kind != UiStateKind.None &&
                (state.Flags & UiStateFlags.Open) != 0;
            if (!open)
            {
                CloseClientModal();
                return true;
            }

            switch (state.Kind)
            {
                case UiStateKind.Pause:
                    return ApplyPause(state);
                case UiStateKind.Dialogue:
                    return ApplyDialogue(state);
                case UiStateKind.MapDifficulty:
                case UiStateKind.MapConfirm:
                case UiStateKind.MapBasic:
                    return ApplyStartUi(state);
                default:
                    CloseClientModal();
                    return true;
            }
        }

        private static bool ApplyPause(UiStateSnapshot state)
        {
            var pause = FindPauseGui();
            if (pause == null)
                return false;
            if (!PrepareClientKind(UiStateKind.Pause))
                return false;

            // PauseManager ejecuta primero los callbacks nativos de tiempo,
            // audio y blur; después se fija la presentación autoritativa.
            RemoteInputLab.SetMirroredUiPause(true);
            applyingClientState = true;
            try
            {
                if (PauseShowImmediateMethod != null)
                    PauseShowImmediateMethod.Invoke(pause, null);
                SetField(PauseStateField, pause,
                    AbstractPauseGUI.State.Paused);
                SetField(PauseSelectionField, pause,
                    (int)state.Selection);
                if (PauseUpdateSelectionMethod != null)
                    PauseUpdateSelectionMethod.Invoke(pause, null);
            }
            finally
            {
                applyingClientState = false;
            }
            clientOpen = true;
            return true;
        }

        private static bool ApplyStartUi(UiStateSnapshot state)
        {
            AbstractMapSceneStartUI ui;
            if (state.Kind == UiStateKind.MapDifficulty)
                ui = MapDifficultySelectStartUI.Current;
            else if (state.Kind == UiStateKind.MapConfirm)
                ui = MapConfirmStartUI.Current;
            else
                ui = MapBasicStartUI.Current;
            if (ui == null)
                return false;

            var alreadyOpen = clientOpen && clientKind == state.Kind;
            if (!PrepareClientKind(state.Kind))
                return false;

            applyingClientState = true;
            try
            {
                ClearStartUiAuthority(ui);
                if (StartUiLevelField != null)
                    StartUiLevelField.SetValue(ui, state.Text ?? string.Empty);
                if (!alreadyOpen)
                {
                    var player = FindMenuPlayer(state.Owner);
                    if (player == null)
                        return false;
                    if (ui is MapDifficultySelectStartUI)
                        ((MapDifficultySelectStartUI)ui).In(player);
                    else if (ui is MapConfirmStartUI)
                        ((MapConfirmStartUI)ui).In(player);
                    else
                        ((MapBasicStartUI)ui).In(player);
                }

                ClearStartUiAuthority(ui);
                if (state.Kind == UiStateKind.MapDifficulty)
                    ApplyDifficulty((MapDifficultySelectStartUI)ui, state);
                else if (state.Kind == UiStateKind.MapConfirm)
                    ApplyCoins((MapConfirmStartUI)ui, state.AuxMask);
                if ((state.Flags & UiStateFlags.Loading) != 0)
                    SetField(StartUiStateField, ui,
                        AbstractMapSceneStartUI.State.Loading);
            }
            finally
            {
                ClearStartUiAuthority(ui);
                applyingClientState = false;
            }

            clientOpen = true;
            return true;
        }

        private static bool ApplyDialogue(UiStateSnapshot state)
        {
            var bubble = SpeechBubble.Instance;
            if (bubble == null)
                return false;
            if (!PrepareClientKind(UiStateKind.Dialogue))
                return false;

            var phaseChanged = !clientOpen ||
                clientDialogueSubject != state.SubjectId ||
                clientDialogueStep != state.StepId ||
                clientDialogueMask != state.AuxMask ||
                clientDialogueText != (state.Text ?? string.Empty) ||
                !ChoicesEqual(clientDialogueChoices, state.Choices);

            applyingClientState = true;
            try
            {
                SetField(SpeechBasePositionField, bubble,
                    new Vector2(state.BaseX, state.BaseY));
                SetField(SpeechPanPositionField, bubble,
                    new Vector2(state.PanX, state.PanY));
                SetField(SpeechMaxLinesField, bubble,
                    (int)state.MaxLines);
                SetField(SpeechTailOnLeftField, bubble,
                    (state.Flags & UiStateFlags.TailOnLeft) != 0);
                SetField(SpeechExpandRightField, bubble,
                    (state.Flags & UiStateFlags.ExpandRight) != 0);
                SetField(SpeechHideTailField, bubble,
                    (state.Flags & UiStateFlags.HideTail) != 0);
                SetField(SpeechHideOptionsField, bubble,
                    unchecked((int)state.AuxMask));

                desiredDialogueWaiting =
                    (state.Flags & UiStateFlags.Waiting) != 0;
                desiredDialogueSelection = state.Selection;
                clientDialogueChoices = state.Choices == null ? NoChoices :
                    (string[])state.Choices.Clone();
                clientDialogueMask = state.AuxMask;
                visibleDialogueChoiceCount = VisibleChoiceCount(
                    clientDialogueChoices, clientDialogueMask);

                if (phaseChanged)
                {
                    CancelDialogueFlagCleanup(bubble);
                    NormalizeSpeechAppearance(bubble);
                    SetField(SpeechWaitForFadeField, bubble, false);
                    SetField(SpeechPreventQuitField, bubble, false);
                    var visibleChoices = FilterChoices(clientDialogueChoices,
                        clientDialogueMask);
                    SetField(SpeechWaitingField, bubble,
                        desiredDialogueWaiting);
                    if (visibleChoices.Count == 0)
                        bubble.Show(state.Text ?? string.Empty);
                    else
                        bubble.Show(state.Text ?? string.Empty, visibleChoices);
                    clientDialogueSubject = state.SubjectId;
                    clientDialogueStep = state.StepId;
                    clientDialogueText = state.Text ?? string.Empty;
                }
            }
            finally
            {
                applyingClientState = false;
            }

            clientOpen = true;
            MaintainClientDialogue();
            return true;
        }

        private static bool PrepareClientKind(UiStateKind kind)
        {
            if (clientOpen && clientKind != kind)
                CloseClientModal();
            clientKind = kind;
            return true;
        }

        private static void MaintainClientDialogue()
        {
            if (!clientOpen || clientKind != UiStateKind.Dialogue)
                return;
            var bubble = SpeechBubble.Instance;
            if (bubble == null)
                return;

            SetField(SpeechWaitingField, bubble, desiredDialogueWaiting);
            if (bubble.displayState !=
                SpeechBubble.DisplayState.WaitForSelection)
                return;

            var coroutine = GetField<Coroutine>(SpeechShowCoroutineField,
                bubble, null);
            if (coroutine != null)
            {
                bubble.StopCoroutine(coroutine);
                SetField<Coroutine>(SpeechShowCoroutineField, bubble, null);
            }
            SetField(SpeechWaitForFadeField, bubble, false);

            if (visibleDialogueChoiceCount <= 0)
                return;
            var selection = Mathf.Clamp(desiredDialogueSelection, 0,
                visibleDialogueChoiceCount - 1);
            SetField(SpeechChoiceIndexField, bubble, selection);
            var root = GetField<RectTransform>(SpeechCursorRootField,
                bubble, null);
            if (root != null && SpeechGetCursorPositionMethod != null)
            {
                root.anchoredPosition = (Vector2)SpeechGetCursorPositionMethod.Invoke(
                    bubble, new object[] { selection,
                        visibleDialogueChoiceCount });
            }
            var cursor = GetField<Graphic>(SpeechCursorField, bubble, null);
            if (cursor != null)
            {
                var color = cursor.color;
                color.a = desiredDialogueWaiting ? 0f : 1f;
                cursor.color = color;
            }
        }

        private static void ApplyDifficulty(MapDifficultySelectStartUI ui,
            UiStateSnapshot state)
        {
            var selection = Mathf.Clamp(state.Selection, 0, 2);
            var mask = state.AuxMask & 7u;
            mask |= 1u << selection;
            var options = new List<Level.Mode>(3);
            for (var i = 0; i <= 2; i++)
            {
                if ((mask & (1u << i)) != 0)
                    options.Add((Level.Mode)i);
            }
            if (DifficultyOptionsField != null)
                DifficultyOptionsField.SetValue(ui, options.ToArray());
            var index = options.IndexOf((Level.Mode)selection);
            if (DifficultyIndexField != null)
                DifficultyIndexField.SetValue(ui, Mathf.Max(0, index));

            SetActive(DifficultyEasyField, ui, (mask & 1u) != 0);
            SetActive(DifficultyNormalField, ui, (mask & 2u) != 0);
            SetActive(DifficultyHardField, ui, (mask & 4u) != 0);
            SetActive(DifficultyNormalSeparatorField, ui,
                (mask & 1u) != 0 && (mask & 2u) != 0);
            SetActive(DifficultyHardSeparatorField, ui,
                (mask & 4u) != 0);

            Level.SetCurrentMode((Level.Mode)selection);
            ApplyDifficultyCursor(ui, selection);
            ApplyDifficultyColors(ui, selection);
        }

        private static void ApplyDifficultyCursor(
            MapDifficultySelectStartUI ui, int selection)
        {
            var cursor = GetField<RectTransform>(DifficultyCursorField,
                ui, null);
            FieldInfo targetField = selection == 0 ? DifficultyEasyField :
                selection == 2 ? DifficultyHardField : DifficultyNormalField;
            var target = GetField<RectTransform>(targetField, ui, null);
            if (cursor == null || target == null)
                return;

            var position = cursor.position;
            position.x = target.position.x;
            cursor.position = position;
            cursor.sizeDelta = new Vector2(target.sizeDelta.x + 30f,
                target.sizeDelta.y + 20f);
        }

        private static void ApplyDifficultyColors(
            MapDifficultySelectStartUI ui, int selection)
        {
            var texts = DifficultyTextsField == null ? null :
                DifficultyTextsField.GetValue(ui) as Array;
            if (texts == null)
                return;
            var selected = GetField(DifficultySelectedColorField, ui,
                Color.white);
            var unselected = GetField(DifficultyUnselectedColorField, ui,
                Color.white);
            for (var i = 0; i < texts.Length; i++)
            {
                var graphic = texts.GetValue(i) as Graphic;
                if (graphic != null)
                    graphic.color = i == selection ? selected : unselected;
            }
        }

        private static void ApplyCoins(MapConfirmStartUI ui, uint mask)
        {
            for (var i = 0; i < ConfirmCoinFields.Length; i++)
            {
                var collected = (mask & (1u << i)) != 0;
                var coin = GetBehaviour(ConfirmCoinFields[i], ui);
                var empty = GetBehaviour(ConfirmEmptyCoinFields[i], ui);
                if (coin != null)
                    coin.enabled = collected;
                if (empty != null)
                    empty.enabled = !collected;
            }
        }

        private static MapPlayerController FindMenuPlayer(byte owner)
        {
            var map = Map.Current;
            if (map == null || map.players == null)
                return null;
            var preferred = owner == (byte)PlayerId.PlayerTwo ? 1 : 0;
            if (preferred < map.players.Length && map.players[preferred] != null)
                return map.players[preferred];
            for (var i = 0; i < map.players.Length; i++)
            {
                if (map.players[i] != null)
                    return map.players[i];
            }
            return null;
        }

        private static void ClearStartUiAuthority(AbstractMapSceneStartUI ui)
        {
            if (ui == null)
                return;
            if (StartUiLoadEventField != null)
                StartUiLoadEventField.SetValue(ui, null);
            if (StartUiBackEventField != null)
                StartUiBackEventField.SetValue(ui, null);
            if (StartUiPlayerField != null)
                StartUiPlayerField.SetValue(ui, null);
        }

        private static void CloseClientModal()
        {
            if (!clientOpen && clientKind == UiStateKind.None)
                return;

            applyingClientState = true;
            try
            {
                if (clientKind == UiStateKind.Dialogue)
                    CloseDialogue();
                else if (clientKind == UiStateKind.Pause)
                    ClosePause();
                else
                    CloseStartMenus();
            }
            catch { }
            finally
            {
                applyingClientState = false;
            }

            clientOpen = false;
            clientKind = UiStateKind.None;
            clientDialogueSubject = int.MinValue;
            clientDialogueStep = int.MinValue;
            clientDialogueText = string.Empty;
            clientDialogueMask = 0;
            clientDialogueChoices = NoChoices;
            desiredDialogueSelection = -1;
            visibleDialogueChoiceCount = 0;
            desiredDialogueWaiting = false;
        }

        private static void CloseDialogue()
        {
            var bubble = SpeechBubble.Instance;
            if (bubble == null)
                return;
            CancelDialogueFlagCleanup(bubble);
            NormalizeSpeechAppearance(bubble);
            var coroutine = GetField<Coroutine>(SpeechShowCoroutineField,
                bubble, null);
            if (coroutine != null)
            {
                bubble.StopCoroutine(coroutine);
                SetField<Coroutine>(SpeechShowCoroutineField, bubble, null);
            }
            // Mantiene Update() inerte también durante el fade de cierre. La
            // siguiente fase reflejada sobrescribe ambos valores antes de Show.
            SetField(SpeechWaitingField, bubble, true);
            SetField(SpeechWaitForFadeField, bubble, true);
            SetField(SpeechPreventQuitField, bubble, false);
            bubble.Dismiss();
            var generation = dialogueVisualGeneration;
            dialogueFlagCleanup = bubble.StartCoroutine(
                ClearDialogueFlagsAfterHidden(bubble, generation));
        }

        private static IEnumerator ClearDialogueFlagsAfterHidden(
            SpeechBubble bubble, uint generation)
        {
            while (bubble != null && generation == dialogueVisualGeneration &&
                bubble.displayState != SpeechBubble.DisplayState.Hidden)
                yield return null;
            if (bubble == null || generation != dialogueVisualGeneration)
                yield break;
            SetField(SpeechWaitingField, bubble, false);
            SetField(SpeechWaitForFadeField, bubble, false);
            dialogueFlagCleanup = null;
        }

        private static void CancelDialogueFlagCleanup(SpeechBubble bubble)
        {
            dialogueVisualGeneration++;
            if (dialogueVisualGeneration == 0)
                dialogueVisualGeneration = 1;
            if (bubble != null && dialogueFlagCleanup != null)
                bubble.StopCoroutine(dialogueFlagCleanup);
            dialogueFlagCleanup = null;
        }

        private static void NormalizeSpeechAppearance(SpeechBubble bubble)
        {
            if (bubble != null && bubble.displayState ==
                SpeechBubble.DisplayState.FadeIn)
            {
                SetField(SpeechDisplayStateField, bubble,
                    SpeechBubble.DisplayState.Showing);
            }
        }

        private static void ClosePause()
        {
            RemoteInputLab.SetMirroredUiPause(false);
            try
            {
                var pause = FindPauseGui();
                if (pause != null)
                {
                    if (PauseHideImmediateMethod != null)
                        PauseHideImmediateMethod.Invoke(pause, null);
                    SetField(PauseStateField, pause,
                        AbstractPauseGUI.State.Unpaused);
                }
            }
            finally
            {
                RemoteInputLab.SetMirroredUiPause(false);
            }
        }

        private static void CloseStartMenus()
        {
            CloseStartMenu(MapDifficultySelectStartUI.Current);
            CloseStartMenu(MapConfirmStartUI.Current);
            CloseStartMenu(MapBasicStartUI.Current);
        }

        private static void CloseStartMenu(AbstractMapSceneStartUI ui)
        {
            if (ui == null)
                return;
            ClearStartUiAuthority(ui);
            if (ui.CurrentState != AbstractMapSceneStartUI.State.Inactive)
                ui.Out();
            ClearStartUiAuthority(ui);
        }

        private static LevelPauseGUI FindPauseGui()
        {
            if (cachedPauseGui != null)
                return cachedPauseGui;
            cachedPauseGui = UnityEngine.Object.FindObjectOfType(
                typeof(LevelPauseGUI)) as LevelPauseGUI;
            return cachedPauseGui;
        }

        private static bool PauseIsVisible(LevelPauseGUI pause)
        {
            if (pause == null)
                return false;
            if (pause.state == AbstractPauseGUI.State.Paused)
                return true;
            if (pause.state != AbstractPauseGUI.State.Animating)
                return false;
            var canvas = GetField<CanvasGroup>(PauseCanvasField, pause, null);
            return canvas != null && canvas.alpha > 0.01f;
        }

        private static List<string> FilterChoices(string[] choices,
            uint hiddenMask)
        {
            var visible = new List<string>();
            if (choices == null)
                return visible;
            for (var i = 0; i < choices.Length; i++)
            {
                if (i < 32 && (hiddenMask & (1u << i)) != 0)
                    continue;
                visible.Add(choices[i] ?? string.Empty);
            }
            return visible;
        }

        private static int VisibleChoiceCount(string[] choices,
            uint hiddenMask)
        {
            if (choices == null)
                return 0;
            var count = 0;
            for (var i = 0; i < choices.Length; i++)
            {
                if (i < 32 && (hiddenMask & (1u << i)) != 0)
                    continue;
                count++;
            }
            return count;
        }

        private static bool ChoicesEqual(string[] left, string[] right)
        {
            left = left ?? NoChoices;
            right = right ?? NoChoices;
            if (left.Length != right.Length)
                return false;
            for (var i = 0; i < left.Length; i++)
            {
                if (!string.Equals(left[i] ?? string.Empty,
                    right[i] ?? string.Empty, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        private static UiStateSnapshot CloneState(UiStateSnapshot state)
        {
            state.Text = state.Text ?? string.Empty;
            state.Choices = state.Choices == null ? NoChoices :
                (string[])state.Choices.Clone();
            return state;
        }

        private static void NormalizeForTransport(ref UiStateSnapshot state)
        {
            state.Text = LimitUtf8(state.Text,
                LanUiStatePacketCodec.MaxTextBytes);
            var source = state.Choices ?? NoChoices;
            var count = Math.Min(source.Length,
                LanUiStatePacketCodec.MaxChoices);
            if (count == 0)
            {
                state.Choices = NoChoices;
                return;
            }

            var choices = new string[count];
            for (var i = 0; i < count; i++)
                choices[i] = LimitUtf8(source[i],
                    LanUiStatePacketCodec.MaxChoiceBytes);
            state.Choices = choices;
        }

        private static string LimitUtf8(string value, int maxBytes)
        {
            value = value ?? string.Empty;
            if (value.Length == 0)
                return string.Empty;

            // El encoder tolerante reemplaza cualquier surrogate aislado para
            // que el codec estricto nunca interrumpa el Tick del host.
            var bytes = LenientUtf8.GetBytes(value);
            if (bytes.Length <= maxBytes)
            {
                var canonical = LenientUtf8.GetString(bytes);
                return string.Equals(canonical, value,
                    StringComparison.Ordinal) ? value : canonical;
            }

            var length = maxBytes;
            while (length > 0 &&
                (bytes[length] & 0xC0) == 0x80)
                length--;
            return LenientUtf8.GetString(bytes, 0, length);
        }

        private static bool IsNewerSequence(uint value, uint previous)
        {
            return unchecked((int)(value - previous)) > 0;
        }

        private static T GetField<T>(FieldInfo field, object instance,
            T fallback)
        {
            if (field == null || instance == null)
                return fallback;
            var value = field.GetValue(instance);
            return value is T ? (T)value : fallback;
        }

        private static void SetField<T>(FieldInfo field, object instance,
            T value)
        {
            if (field != null && instance != null)
                field.SetValue(instance, value);
        }

        private static Behaviour GetBehaviour(FieldInfo field,
            object instance)
        {
            return field == null || instance == null ? null :
                field.GetValue(instance) as Behaviour;
        }

        private static void SetActive(FieldInfo field, object instance,
            bool active)
        {
            var component = field == null || instance == null ? null :
                field.GetValue(instance) as Component;
            if (component != null)
                component.gameObject.SetActive(active);
        }
    }
}
