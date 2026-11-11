using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace CampoMinadoVR
{
    /// <summary>
    /// Raio de uma mao (controle ou hand tracking).
    ///
    /// Aponta para uma celula do tabuleiro e, no gatilho ou na pinca,
    /// a mao direita abre a celula e a esquerda coloca/tira a bandeira.
    ///
    /// Criado pelo MinesweeperPlayerInput, um para cada mao.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    public class MinesweeperHandPointer : MonoBehaviour
    {
        const float LineWidth = 0.006f;
        const float MaxLineLength = 12f;
        const float NoTargetAlpha = 0.25f;
        const float HapticDuration = 0.08f;

        static readonly Color RevealColor = new Color(0.35f, 0.95f, 0.55f);
        static readonly Color FlagColor = new Color(1f, 0.4f, 0.3f);

        /// <summary>Uma origem de pose, para a mesma mao ter controle e hand tracking.</summary>
        sealed class PoseSource
        {
            public InputAction tracked;
            public InputAction position;
            public InputAction rotation;
        }

        [Range(0f, 1f)] public float revealHaptic = 0.25f;
        [Range(0f, 1f)] public float flagHaptic = 0.6f;

        bool isRightHand;
        MinesweeperGrid grid;
        Transform trackingSpace;
        HapticImpulsePlayer haptics;

        PoseSource[] poseSources;
        InputAction clickAction;
        LineRenderer line;
        Material lineMaterial;
        MinesweeperCell hoveredCell;

        /// <summary>Prepara o ponteiro. Chamado logo apos o AddComponent.</summary>
        public void Initialize(bool rightHand, MinesweeperGrid targetGrid, Transform cameraOffset, HapticImpulsePlayer hapticPlayer)
        {
            isRightHand = rightHand;
            grid = targetGrid;
            trackingSpace = cameraOffset;
            haptics = hapticPlayer;

            string hand = rightHand ? "{RightHand}" : "{LeftHand}";

            // A primeira origem rastreada vence: o controle tem prioridade sobre a mao.
            poseSources = new[]
            {
                CreatePoseSource($"<XRController>{hand}/isTracked", $"<XRController>{hand}/pointerPosition", $"<XRController>{hand}/pointerRotation"),
                CreatePoseSource($"<MetaAimHand>{hand}/isTracked", $"<MetaAimHand>{hand}/devicePosition", $"<MetaAimHand>{hand}/deviceRotation"),
                CreatePoseSource($"<XRHandDevice>{hand}/isTracked", $"<XRHandDevice>{hand}/aimPosition", $"<XRHandDevice>{hand}/aimRotation"),
            };

            clickAction = new InputAction("Click", InputActionType.Button);
            clickAction.AddBinding($"<XRController>{hand}/{{TriggerButton}}");
            clickAction.AddBinding($"<MetaAimHand>{hand}/indexPressed");
            clickAction.AddBinding($"<XRHandDevice>{hand}/pinchTouched");

            CreateLine();
            SetActionsEnabled(true);
        }

        /// <summary>Posicao atual da mao em coordenadas de mundo.</summary>
        public bool TryGetPosition(out Vector3 position)
        {
            return TryReadPose(out position, out _);
        }

        void OnEnable()
        {
            SetActionsEnabled(true);
        }

        void OnDisable()
        {
            SetActionsEnabled(false);
            SetHoveredCell(null);
            if (line != null) line.enabled = false;
        }

        void OnDestroy()
        {
            if (poseSources != null)
            {
                foreach (var source in poseSources)
                {
                    source.tracked.Dispose();
                    source.position.Dispose();
                    source.rotation.Dispose();
                }
            }

            clickAction?.Dispose();
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        // LateUpdate: desenha o raio depois da locomocao mover o XR Origin neste frame.
        void LateUpdate()
        {
            if (poseSources == null) return;

            if (!TryReadPose(out var origin, out var rotation))
            {
                SetHoveredCell(null);
                line.enabled = false;
                return;
            }

            var ray = new Ray(origin, rotation * Vector3.forward);
            bool hasCell = grid.TryGetCellAt(ray, out var cell, out var point);

            SetHoveredCell(hasCell ? cell : null);
            DrawLine(origin, point, hasCell);

            if (hasCell && clickAction.WasPressedThisFrame())
                Act(cell);
        }

        void Act(MinesweeperCell cell)
        {
            if (cell.Game != null && (cell.Game.State == GameState.Won || cell.Game.State == GameState.Lost))
                return;

            if (isRightHand)
            {
                if (cell.Revealed || cell.Flagged) return;
                cell.Reveal();
                SendHaptic(revealHaptic);
            }
            else
            {
                if (cell.Revealed) return;
                cell.ToggleFlag();
                SendHaptic(flagHaptic);
            }
        }

        void SendHaptic(float amplitude)
        {
            if (haptics != null && amplitude > 0f)
                haptics.SendHapticImpulse(amplitude, HapticDuration);
        }

        bool TryReadPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;

            if (poseSources == null) return false;

            foreach (var source in poseSources)
            {
                if (!source.tracked.IsPressed()) continue;

                position = trackingSpace.TransformPoint(source.position.ReadValue<Vector3>());
                rotation = trackingSpace.rotation * source.rotation.ReadValue<Quaternion>();
                return true;
            }

            return false;
        }

        void SetHoveredCell(MinesweeperCell cell)
        {
            if (cell == hoveredCell) return;

            if (hoveredCell != null) hoveredCell.SetHovered(false);
            hoveredCell = cell;
            if (hoveredCell != null) hoveredCell.SetHovered(true);
        }

        void DrawLine(Vector3 origin, Vector3 point, bool hasCell)
        {
            var end = origin + Vector3.ClampMagnitude(point - origin, MaxLineLength);

            var color = isRightHand ? RevealColor : FlagColor;
            color.a = hasCell ? 1f : NoTargetAlpha;

            line.enabled = true;
            line.startColor = color;
            line.endColor = color;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
        }

        void CreateLine()
        {
            line = GetComponent<LineRenderer>();

            // Sprites/Default esta na lista de shaders sempre incluidos no build.
            lineMaterial = new Material(Shader.Find("Sprites/Default")) { name = "PointerLine (runtime)" };

            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = LineWidth;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
        }

        void SetActionsEnabled(bool enabledState)
        {
            if (poseSources == null) return;

            foreach (var source in poseSources)
            {
                SetActionEnabled(source.tracked, enabledState);
                SetActionEnabled(source.position, enabledState);
                SetActionEnabled(source.rotation, enabledState);
            }

            SetActionEnabled(clickAction, enabledState);
        }

        static void SetActionEnabled(InputAction action, bool enabledState)
        {
            if (enabledState) action.Enable();
            else action.Disable();
        }

        static PoseSource CreatePoseSource(string trackedPath, string positionPath, string rotationPath)
        {
            return new PoseSource
            {
                tracked = new InputAction("Tracked", InputActionType.Button, trackedPath),
                position = new InputAction("Position", InputActionType.Value, positionPath, expectedControlType: "Vector3"),
                rotation = new InputAction("Rotation", InputActionType.Value, rotationPath, expectedControlType: "Quaternion"),
            };
        }
    }
}
