using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace CampoMinadoVR
{
    /// <summary>
    /// Entrada do jogador no XR Origin. Deixa so as tres acoes do jogo:
    /// andar com as duas maos para frente, abrir (direita) e bandeira (esquerda).
    ///
    /// O MinesweeperGame adiciona este componente sozinho no Play.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XROrigin))]
    public class MinesweeperPlayerInput : MonoBehaviour
    {
        [Header("Gesto de andar")]
        [Tooltip("Distancia das duas maos a frente da cabeca para comecar a andar (metros).")]
        [Min(0f)] public float startReach = 0.40f;

        [Tooltip("Abaixo desta distancia o jogador para. Menor que startReach, para nao oscilar.")]
        [Min(0f)] public float stopReach = 0.32f;

        [Tooltip("Tempo com as maos a frente antes de comecar a andar (segundos).")]
        [Min(0f)] public float startHoldSeconds = 0.15f;

        [Tooltip("Velocidade de caminhada (metros por segundo).")]
        [Min(0f)] public float walkSpeed = 1.5f;

        XROrigin origin;
        ContinuousMoveProvider moveProvider;
        MinesweeperHandPointer leftPointer;
        MinesweeperHandPointer rightPointer;
        float reachHeldTime;

        /// <summary>Verdadeiro enquanto o gesto de andar esta ativo.</summary>
        public bool IsWalking { get; private set; }

        /// <summary>Configura o jogador. Chamado pelo MinesweeperGame depois de ligar as celulas.</summary>
        public void Initialize(MinesweeperGrid grid)
        {
            if (origin != null) return;

            origin = GetComponent<XROrigin>();

            DisableUnusedRigFeatures();
            SetupWalking();

            var cameraOffset = origin.CameraFloorOffsetObject.transform;
            leftPointer = CreatePointer(false, grid, cameraOffset);
            rightPointer = CreatePointer(true, grid, cameraOffset);
        }

        void Update()
        {
            if (origin == null || moveProvider == null) return;

            UpdateWalkGesture();
            moveProvider.leftHandMoveInput.manualValue = IsWalking ? Vector2.up : Vector2.zero;
        }

        void OnDisable()
        {
            IsWalking = false;
            reachHeldTime = 0f;
            if (moveProvider != null)
                moveProvider.leftHandMoveInput.manualValue = Vector2.zero;
        }

        void UpdateWalkGesture()
        {
            if (!TryGetSmallestReach(out float reach))
            {
                IsWalking = false;
                reachHeldTime = 0f;
                return;
            }

            if (IsWalking)
            {
                if (reach < stopReach)
                {
                    IsWalking = false;
                    reachHeldTime = 0f;
                }
                return;
            }

            reachHeldTime = reach >= startReach ? reachHeldTime + Time.deltaTime : 0f;
            IsWalking = reach >= startReach && reachHeldTime >= startHoldSeconds;
        }

        /// <summary>
        /// Quanto a mao mais recuada esta a frente da cabeca, no eixo horizontal do olhar.
        /// Falso se alguma mao nao estiver rastreada ou se o jogador olhar reto para baixo.
        /// </summary>
        bool TryGetSmallestReach(out float reach)
        {
            reach = 0f;

            if (!leftPointer.TryGetPosition(out var left) || !rightPointer.TryGetPosition(out var right))
                return false;

            var head = origin.Camera.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) return false;
            forward.Normalize();

            float leftReach = Vector3.Dot(left - head.position, forward);
            float rightReach = Vector3.Dot(right - head.position, forward);
            reach = Mathf.Min(leftReach, rightReach);
            return true;
        }

        void SetupWalking()
        {
            moveProvider = GetComponentInChildren<ContinuousMoveProvider>(true);
            if (moveProvider == null)
            {
                Debug.LogWarning("[CampoMinado] XR Origin sem ContinuousMoveProvider: o gesto de andar fica desligado.", this);
                return;
            }

            moveProvider.moveSpeed = walkSpeed;

            // O gesto escreve o valor direto; os analogicos deixam de mover o jogador.
            moveProvider.leftHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            moveProvider.leftHandMoveInput.manualValue = Vector2.zero;
            moveProvider.rightHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
        }

        void DisableUnusedRigFeatures()
        {
            // Primeiro o gerenciador, que senao religaria os interactors.
            foreach (var manager in GetComponentsInChildren<ControllerInputActionManager>(true))
                manager.enabled = false;

            foreach (var interactor in GetComponentsInChildren<XRBaseInteractor>(true))
                interactor.gameObject.SetActive(false);

            foreach (var provider in GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (provider is ContinuousMoveProvider || provider is GravityProvider) continue;
                provider.enabled = false;
            }
        }

        MinesweeperHandPointer CreatePointer(bool rightHand, MinesweeperGrid grid, Transform cameraOffset)
        {
            var go = new GameObject(rightHand ? "Right Pointer" : "Left Pointer");
            go.transform.SetParent(transform, false);

            var pointer = go.AddComponent<MinesweeperHandPointer>();
            pointer.Initialize(rightHand, grid, cameraOffset, FindHaptics(rightHand, cameraOffset));
            return pointer;
        }

        static HapticImpulsePlayer FindHaptics(bool rightHand, Transform cameraOffset)
        {
            var controller = cameraOffset.Find(rightHand ? "Right Controller" : "Left Controller");
            return controller != null ? controller.GetComponentInChildren<HapticImpulsePlayer>(true) : null;
        }
    }
}
