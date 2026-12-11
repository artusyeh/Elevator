using UnityEngine;
using UnityEngine.InputSystem;

namespace AlleyStudy
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class AlleyWalker : MonoBehaviour
    {
        public Camera eyes;
        public float speed = 2.2f;
        public float sensitivity = 0.085f;
        [HideInInspector] public bool phoneInterfaceOpen;
        PhoneCameraApp cameraApp;
        [HideInInspector] public bool seated;
        [Range(.1f,1)]public float phoneWalkMultiplier=.65f;
        [Header("Crouch (hold Ctrl)")]
        public float crouchHeight=1.12f;
        public float crouchEyeHeight=.98f;
        [Range(.1f,1)]public float crouchSpeedMultiplier=.5f;
        public float crouchTransitionSpeed=10;
        public bool IsCrouching=>controller!=null&&controller.height<standingHeight-.025f;
        internal float CrouchAmount => Mathf.InverseLerp(standingHeight, crouchHeight, controller.height);
        internal Vector3 GroundVelocity { get; private set; }
        internal const float FullSprintSpeed = 4.55f, TiredSprintSpeed = 3.05f;
        internal const float SprintSeconds = 7f, RecoverySeconds = 10f;
        float stamina = 1f, recoveryDelay, sprintBlend;
        internal float Exertion => Mathf.Clamp01((.72f - stamina) / .72f);
        internal bool Sprinting { get; private set; }
#if UNITY_EDITOR
        public float DevelopmentStamina { get => stamina; set => stamina = Mathf.Clamp01(value); }
        public float DevelopmentSpeed => GroundVelocity.magnitude;
        public float developmentWalk, developmentSprint = FullSprintSpeed, developmentDuration = SprintSeconds, developmentRecovery = RecoverySeconds;
#endif
        float standingHeight,standingEyeHeight,bodyBottom;
        readonly Collider[] crouchHits=new Collider[16];
        [Header("Procedural Camera Movement (toggle with `)")]
        public ProceduralCameraBob cameraBob = new ProceduralCameraBob();
        [Header("Breathing Animation")]
        public ProceduralBreathing breathing = new ProceduralBreathing();
        public static bool RealisticCameraMotionEnabled => !GameOptions.Current.disableWalkingMotion;

        public void ToggleRealisticCameraMotion()
        {
            GameOptions.Current.disableWalkingMotion = RealisticCameraMotionEnabled;
            cameraBob?.Reset();
            if (Application.isPlaying) GameOptions.Save();
        }

        void ReadCameraMotionToggle(Keyboard keyboard)
        {
            if (keyboard == null || !keyboard.backquoteKey.wasPressedThisFrame || TypingInTextField()) return;
            ToggleRealisticCameraMotion();
        }

        static bool TypingInTextField()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            return selected != null && (selected.GetComponent<UnityEngine.UI.InputField>() != null ||
                selected.GetComponent("TMP_InputField") != null);
        }

        AkiPlayerVisual bodyVisual;
        InteractionScanner cameraScanner;
        float normalFieldOfView, fallbackGaitPhase;
        internal float GaitCadenceMultiplier => cameraBob != null ? Mathf.Clamp(cameraBob.cadence, .5f, 1.5f) : 1;
        float pitch;
        float vertical;
        public void SyncLookPitch(){cameraBob?.Reset();pitch=eyes.transform.localEulerAngles.x;if(pitch>180)pitch-=360;}
        CharacterController controller;
        void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingHeight = controller.height;
            bodyBottom = controller.center.y - controller.height * .5f;
            standingEyeHeight = eyes.transform.localPosition.y;
            normalFieldOfView = eyes.fieldOfView;
            cameraScanner = GetComponent<InteractionScanner>();
            AkiPlayerVisual.Install(this);
            bodyVisual = GetComponent<AkiPlayerVisual>();
        }
        public void TickCrouch(bool held,float dt)
        {
            if(seated||controller==null||!controller.enabled)return;
            if(!held&&IsCrouching)
            {
                Vector3 bottom=transform.position+Vector3.up*(bodyBottom+controller.radius+.015f);
                Vector3 top=transform.position+Vector3.up*(bodyBottom+standingHeight-controller.radius);
                int count=Physics.OverlapCapsuleNonAlloc(bottom,top,controller.radius*.94f,crouchHits,~0,QueryTriggerInteraction.Ignore);
                if(count==crouchHits.Length)held=true;
                for(int i=0;i<count;i++)if(crouchHits[i]!=null&&!crouchHits[i].transform.IsChildOf(transform)){held=true;break;}
            }
            float blend=1-Mathf.Exp(-Mathf.Max(1,crouchTransitionSpeed)*dt);
            controller.height=Mathf.Lerp(controller.height,held?Mathf.Max(controller.radius*2+.02f,crouchHeight):standingHeight,blend);
            var center=controller.center;center.y=bodyBottom+controller.height*.5f;controller.center=center;
            var eye=eyes.transform.localPosition;eye.y=Mathf.Lerp(eye.y,held?crouchEyeHeight:standingEyeHeight,blend);eyes.transform.localPosition=eye;
        }
        void OnEnable() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        void OnDisable() { cameraBob?.Reset(); GroundVelocity = Vector3.zero; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        void Update()
        {
            // Remove last frame's additive pose before any look/crouch/cinematic camera work.
            cameraBob?.Restore();
            GroundVelocity = Vector3.zero;
            if (!CameraBobAllowed) cameraBob?.Reset();
            if(GameTransitions.Busy||GameShell.Paused)return;
            var narrativeUi=GetComponent<InteractionScanner>();
            if(StoryDirector.Active!=null&&StoryDirector.Active.Opening||narrativeUi!=null&&(narrativeUi.documentOpen||narrativeUi.cutscenePlaying||narrativeUi.menuOpen)){Step(Vector2.zero,Time.deltaTime,false);return;}
            var k = Keyboard.current; var m = Mouse.current;
            if (k == null || m == null || eyes == null) { Step(Vector2.zero, Time.deltaTime, false); return; }
            if (Application.isFocused) ReadCameraMotionToggle(k);
            var dialogue = StoryDirector.DialogueRestrictions;
            bool canMove = (dialogue & DialogueControls.Movement)==0;
            if(canMove && (Cursor.lockState==CursorLockMode.Locked||phoneInterfaceOpen))TickCrouch(k.leftCtrlKey.isPressed||k.rightCtrlKey.isPressed,Time.deltaTime);
            if(phoneInterfaceOpen)
            {
                if(cameraApp==null)cameraApp=GetComponentInChildren<PhoneCameraApp>(true);
                if((dialogue&DialogueControls.Look)==0&&cameraApp!=null&&cameraApp.WantsAim)ApplyLook(m.delta.ReadValue());
                Vector2 phoneMove=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                Step(canMove?phoneMove:Vector2.zero,Time.deltaTime,false);return;
            }
            if (k.escapeKey.wasPressedThisFrame&&!GameShell.ConsumedEscape) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (m.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (Cursor.lockState != CursorLockMode.Locked) { Step(Vector2.zero, Time.deltaTime, false); return; }
            if((dialogue & DialogueControls.Look)==0)
                ApplyLook(m.delta.ReadValue());
            Vector2 move = new Vector2((k.dKey.isPressed ? 1 : 0)-(k.aKey.isPressed ? 1 : 0),(k.wKey.isPressed ? 1 : 0)-(k.sKey.isPressed ? 1 : 0));
            Step(canMove?move:Vector2.zero, Time.deltaTime, k.leftShiftKey.isPressed);
        }
        bool CameraBobAllowed => RealisticCameraMotionEnabled && isActiveAndEnabled && eyes != null && eyes.isActiveAndEnabled &&
            controller != null && controller.enabled && !seated && Time.timeScale > 0 &&
            !GameShell.Paused && !GameTransitions.Busy &&
            (StoryDirector.Active == null || !StoryDirector.Active.Opening) &&
            (StoryDirector.DialogueRestrictions & (DialogueControls.Movement | DialogueControls.Look)) == 0 &&
            (cameraScanner == null || (!cameraScanner.documentOpen && !cameraScanner.cutscenePlaying && !cameraScanner.menuOpen)) &&
            (bodyVisual == null || !bodyVisual.CinematicCamera);

        internal void ApplyCameraBob(float phase, float dt)
        {
            if (cameraBob == null) return;
            if (!CameraBobAllowed) { cameraBob.Reset(); return; }
            float movingSpeed = controller.isGrounded ? GroundVelocity.magnitude : 0;
            float zoom = Mathf.InverseLerp(normalFieldOfView, normalFieldOfView * .5f, eyes.fieldOfView);
            float speedRatio = movingSpeed / Mathf.Max(.1f, speed);
            cameraBob.Tick(eyes.transform, phase, movingSpeed, speed, CrouchAmount, phoneInterfaceOpen, zoom, dt,
                breathing != null ? breathing.CameraOffset(speedRatio) : Vector3.zero,
                breathing != null ? breathing.CameraPitch(speedRatio) : 0,
                PlayerFearAudio.CameraFlinch);
        }

        void LateUpdate()
        {
            // Advance breathing once, even when camera motion is disabled. The character keeps breathing.
            if (!GameShell.Paused && !GameTransitions.Busy)
                breathing?.Tick(GroundVelocity.magnitude / Mathf.Max(.1f, speed), Time.deltaTime,
                    PlayerFearAudio.Stress*Mathf.Clamp01(GameOptions.Current.shake));
            // The full body applies bob before solving the phone hand. Support players without that body too.
            if (bodyVisual != null && bodyVisual.isActiveAndEnabled) return;
            if (GroundVelocity.magnitude > .05f)
                fallbackGaitPhase = Mathf.Repeat(fallbackGaitPhase + Time.deltaTime *
                    AkiPlayerVisual.GaitCadence(GroundVelocity.magnitude, speed) * GaitCadenceMultiplier, 1);
            ApplyCameraBob(fallbackGaitPhase, Time.deltaTime);
        }

        void ApplyLook(Vector2 input)
        {
            Vector2 delta=input*sensitivity*GameOptions.Current.sensitivity;
            transform.Rotate(0,delta.x,0);
            pitch=Mathf.Clamp(pitch+(GameOptions.Current.invertY?delta.y:-delta.y),-80,80);
            eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }
        internal void ResetLiftGrounding() => vertical=0;

        public void Step(Vector2 input, float dt, bool sprint)
        {
            GroundVelocity = Vector3.zero;
            Sprinting=false;
            if(seated || dt <= 0)return;
            if (controller == null) controller = GetComponent<CharacterController>();
            if (!controller.enabled) return;
            input = Vector2.ClampMagnitude(input, 1);
            vertical = controller.isGrounded && vertical < 0 ? -2 : vertical - 20 * dt;
            float walkSpeed=speed, topSpeed = FullSprintSpeed, duration = SprintSeconds, recovery = RecoverySeconds;
#if UNITY_EDITOR
            if (StoryDirector.Active?.IsDevelopmentPreview == true)
            {
                walkSpeed = developmentWalk>0?developmentWalk:speed;
                topSpeed = Mathf.Max(walkSpeed,developmentSprint);
                duration = developmentDuration;
                recovery = developmentRecovery;
            }
#endif
            Sprinting = sprint && !phoneInterfaceOpen && !IsCrouching && input.sqrMagnitude > .04f;
            if (Sprinting)
            {
                stamina = Mathf.Max(0, stamina - dt / duration);
                recoveryDelay = .9f;
            }
            else
            {
                recoveryDelay = Mathf.Max(0, recoveryDelay - dt);
                if (recoveryDelay == 0) stamina = Mathf.Min(1, stamina + dt / recovery);
            }
            sprintBlend = Mathf.MoveTowards(sprintBlend, Sprinting ? 1 : 0, dt * (Sprinting ? 4.6f : 7f));
            float tired = Mathf.Max(walkSpeed, Mathf.Min(TiredSprintSpeed, topSpeed));
            float runSpeed = Mathf.Lerp(tired, topSpeed, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.02f, .38f, stamina)));
            float pace = phoneInterfaceOpen || IsCrouching ? walkSpeed : Mathf.Lerp(walkSpeed, runSpeed, sprintBlend);
            pace *= (phoneInterfaceOpen ? phoneWalkMultiplier : 1) * (IsCrouching ? crouchSpeedMultiplier : 1);
            Vector3 velocity = (transform.right * input.x + transform.forward * input.y) * pace;
            velocity.y = vertical;
            Vector3 previous = transform.position;
            controller.Move(velocity * dt);
            GroundVelocity = dt > 0 ? Vector3.ProjectOnPlane((transform.position - previous) / dt, Vector3.up) : Vector3.zero;
            StoryDirector.ObservePlayerStairs(this,previous,transform.position);
        }
    }
}
