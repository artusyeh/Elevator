using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace AlleyStudy
{
    [DefaultExecutionOrder(400)]
    [DisallowMultipleComponent]
    public sealed class AkiPlayerVisual : MonoBehaviour
    {
        [System.Serializable]
        struct Limb
        {
            public Transform upper, lower, tip;
            public Vector3 restTip;
            public Quaternion restTipRotation;
            public Quaternion upperInKneeFrame, lowerInKneeFrame;
        }

        const float FootSupport = .58f;
        AlleyWalker walker;
        CharacterController controller;
        Transform rig, hips, spine, chest, head, leftEye, rightEye;
        Transform[] bones;
        Quaternion[] restRotations;
        Vector3 hipsRest, movement, cameraRest, chestRestPosition;
        Limb leftArm, rightArm, leftLeg, rightLeg;
        Transform rightClavicle;
        Vector3 clavicleRestPosition;
        Quaternion relaxedRightWrist, upperArmInElbowPlane;
        Transform[] rightFingers;
        SkinnedMeshRenderer headMesh, worldSkin, firstPersonSkin, firstPersonTorso;
        SkinnedMeshRenderer[] fullBodyMeshes;
        readonly Stack<Camera> renderingViews = new();
        struct GripContours
        {
            readonly int reach, bend, fold;

            public GripContours(Mesh mesh)
            {
                reach = mesh.GetBlendShapeIndex("GripReach");
                bend = mesh.GetBlendShapeIndex("GripBend");
                fold = mesh.GetBlendShapeIndex("GripFold");
            }

            public void Apply(SkinnedMeshRenderer skin, Vector3 weights)
            {
                if (reach >= 0) skin.SetBlendShapeWeight(reach, weights.x);
                if (bend >= 0) skin.SetBlendShapeWeight(bend, weights.y);
                if (fold >= 0) skin.SetBlendShapeWeight(fold, weights.z);
            }
        }
        GripContours worldGrip, firstPersonGrip;
        Vector3 contourWeights;
        PhonePresentation phone;
        AkiPhoneGripPose phoneGrip;
        Transform doubleCallHandset;
        AkiFootsteps footsteps;
        readonly Collider[] armObstacles = new Collider[16];
        float elbowClearanceAngle;
        Quaternion leftPalmInWrist, rightPalmInWrist, leftFootFacing, rightFootFacing;
        float capsuleBottom, phase, crouch, sit, seatedDrop, seatedFloorHeight, deathFloorHeight, death, gaitReachDrop;
        bool cinematicCamera;
        bool externalDeathCamera, keyedDeath;
        float inspectHands,inspectLeft,inspectRight,infectionSpread;
        Material[] ordinaryArmSkin;
        MaterialPropertyBlock armInk;
        Vector3 deathWorldOffset;
        Vector3 deathLeftFoot,deathRightFoot;
        Vector3? deathBraceTarget;
        float deathGround;
        bool deathFloorContact;
        DeathKey keyedPose;
        AnimationClip deathClip;
        float deathClipTime;
        AnimationClip releaseClip;
        float releaseWeight;
        Quaternion[] heldPose;
        internal bool CinematicCamera => cinematicCamera || death > 0;
        internal float GaitPhase => phase;
        internal float AvatarWorldScale => rig!=null?rig.lossyScale.y:1f;
        internal float DeathLeanSide { get; private set; } = 1;
        float deathSideTravel;
        Vector3 deathEyeOffset;

        internal static float GaitCadence(float speed, float walkSpeed)
        {
            float walk = Mathf.InverseLerp(0, walkSpeed, speed);
            float run = Mathf.InverseLerp(walkSpeed, walkSpeed * 1.55f, speed);
            return Mathf.Lerp(.48f, 1.00f, walk) + .36f * run;
        }

        internal static void Install(AlleyWalker walker)
        {
            var prefab = Resources.Load<GameObject>("Aki/Aki Player Body");
            if (prefab == null || walker.eyes == null) return;
            var instance = Instantiate(prefab, walker.transform, false);
            var component = walker.gameObject.AddComponent<AkiPlayerVisual>();
            if (component.Bind(walker, instance)) return;
            Debug.LogError("Aki's player body could not bind to its Humanoid Avatar.", walker);
            Destroy(component);
            Destroy(instance);
        }

        internal static void MatchPlayerScale(Transform avatar)
        {
            var source=InteractionScanner.Active?.GetComponent<AkiPlayerVisual>();
            if(source==null)return;
            var parentScale=avatar.parent!=null?avatar.parent.lossyScale:Vector3.one;
            float scale=source.AvatarWorldScale;
            avatar.localScale=new Vector3(scale/parentScale.x,scale/parentScale.y,scale/parentScale.z);
        }

        internal static AkiPlayerVisual BindDouble(GameObject instance)
        {
            var animator=instance.GetComponentInChildren<Animator>();
            if(animator==null||!animator.isHuman)return null;
            var visual=instance.AddComponent<AkiPlayerVisual>();
            visual.rig=instance.transform;
            visual.BindGait(animator);
            visual.PoseDouble(0,0);
            return visual;
        }

        bool Bind(AlleyWalker player, GameObject instance)
        {
            walker = player;
            controller = player.GetComponent<CharacterController>();
            var animator = instance.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return false;
            rig = instance.transform;
            capsuleBottom = controller.center.y - controller.height * .5f;
            rig.localPosition = Vector3.up * capsuleBottom;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            rightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
            if (leftEye == null || rightEye == null) return false;
            cameraRest = walker.eyes.transform.localPosition;
            float rigEyeHeight = rig.InverseTransformPoint((leftEye.position + rightEye.position) * .5f).y;
            float cameraHeight = cameraRest.y - capsuleBottom + controller.skinWidth;
            rig.localScale = Vector3.one * (cameraHeight / rigEyeHeight);
            BindGait(animator);
            upperArmInElbowPlane = Quaternion.Inverse(Quaternion.LookRotation(
                rightArm.lower.position - rightArm.upper.position, rightArm.tip.position - rightArm.lower.position)) *
                rightArm.upper.rotation;
            rightFingers = new Transform[AkiPhoneGripPose.JointCount];
            for (int joint = 0; joint < rightFingers.Length; joint++)
                rightFingers[joint] = animator.GetBoneTransform(HumanBodyBones.RightThumbProximal + joint);
            rightClavicle = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            if (rightClavicle != null) clavicleRestPosition = rightClavicle.localPosition;
            PoseRestingArm(rightArm, rightLeg, rightPalmInWrist, 0);
            relaxedRightWrist = rightArm.tip.localRotation;
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = restRotations[i];
            return BindPlayerRenderers(instance);
        }

        void BindGait(Animator animator)
        {
            hips=animator.GetBoneTransform(HumanBodyBones.Hips);
            spine=animator.GetBoneTransform(HumanBodyBones.Spine);
            chest=animator.GetBoneTransform(HumanBodyBones.Chest);
            leftArm = ReadLimb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            rightArm = ReadLimb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            leftPalmInWrist = PalmBasis(leftArm.tip, animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal), animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal));
            rightPalmInWrist = PalmBasis(rightArm.tip, animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.RightIndexProximal), animator.GetBoneTransform(HumanBodyBones.RightLittleProximal));
            leftLeg = ReadLeg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            rightLeg = ReadLeg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            leftFootFacing = StraightenFoot(leftLeg, animator.GetBoneTransform(HumanBodyBones.LeftToes));
            rightFootFacing = StraightenFoot(rightLeg, animator.GetBoneTransform(HumanBodyBones.RightToes));
            hipsRest = hips.localPosition;
            chestRestPosition = chest.localPosition;
            bones = hips.GetComponentsInChildren<Transform>();
            restRotations = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) restRotations[i] = bones[i].localRotation;
        }

        bool BindPlayerRenderers(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var renderer in renderers)
            {
                switch (renderer.name)
                {
                    case "Aki_Head": headMesh = renderer; break;
                    case "Aki_VisibleSkin": worldSkin = renderer; break;
                    case "Aki_FirstPersonSkin": firstPersonSkin = renderer; break;
                    case "Aki_FirstPersonTorso": firstPersonTorso = renderer; break;
                }
            }
            if (headMesh == null || worldSkin == null || firstPersonSkin == null)
                return false;
            var bodyMeshes = new List<SkinnedMeshRenderer>(renderers.Length);
            foreach (var renderer in renderers)
                if (renderer != firstPersonSkin && renderer != firstPersonTorso) bodyMeshes.Add(renderer);
            fullBodyMeshes = bodyMeshes.ToArray();
            BindGripContours();
            firstPersonSkin.shadowCastingMode = ShadowCastingMode.Off;
            firstPersonSkin.forceRenderingOff = true;
            firstPersonSkin.updateWhenOffscreen = true;
            if (firstPersonTorso != null)
            {
                firstPersonTorso.forceRenderingOff = true;
                firstPersonTorso.updateWhenOffscreen = true;
                firstPersonTorso.enabled = true;
            }
            phoneGrip = Resources.Load<AkiPhoneGripPose>("Aki/Aki Phone Grip");
            if (phoneGrip != null && (phoneGrip.fingerRotations == null || phoneGrip.fingerRotations.Length != rightFingers.Length))
                phoneGrip = null;
            footsteps = walker.gameObject.AddComponent<AkiFootsteps>();
            return true;
        }

        Quaternion StraightenFoot(Limb leg, Transform toes)
        {
            var forward = Vector3.ProjectOnPlane(rig.InverseTransformDirection(toes.position - leg.tip.position), Vector3.up);
            var aligned = Quaternion.Euler(0, Mathf.Sign(leg.restTip.x) * 1.5f, 0) * Vector3.forward;
            return Quaternion.FromToRotation(forward, aligned) * leg.restTipRotation;
        }

        static Quaternion PalmBasis(Transform wrist, Transform middleJoint, Transform indexJoint, Transform littleJoint)
        {
            Quaternion palm = Quaternion.LookRotation(middleJoint.position - wrist.position, indexJoint.position - littleJoint.position);
            return Quaternion.Inverse(wrist.rotation) * palm;
        }

        Limb ReadLimb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones tip)
        {
            var end = animator.GetBoneTransform(tip);
            return new Limb
            {
                upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower), tip = end,
                restTip = rig.InverseTransformPoint(end.position),
                restTipRotation = Quaternion.Inverse(rig.rotation) * end.rotation
            };
        }

        Limb ReadLeg(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot)
        {
            var leg = ReadLimb(animator, upper, lower, foot);
            leg.upperInKneeFrame = Quaternion.Inverse(Quaternion.LookRotation(leg.lower.position - leg.upper.position, rig.forward)) * leg.upper.rotation;
            leg.lowerInKneeFrame = Quaternion.Inverse(Quaternion.LookRotation(leg.tip.position - leg.lower.position, rig.forward)) * leg.lower.rotation;
            return leg;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void OnDisable()
        {
            ApplyGripContours(0);
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            renderingViews.Clear();
            ShowFirstPerson(false);
        }

        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (walker == null) return;
            renderingViews.Push(camera);
            ShowFirstPerson(camera == walker.eyes && !externalDeathCamera);
        }

        void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (walker == null || renderingViews.Count == 0 || renderingViews.Peek() != camera) return;
            renderingViews.Pop();
            ShowFirstPerson(renderingViews.Count > 0 && renderingViews.Peek() == walker.eyes && !externalDeathCamera);
        }

        void ShowFirstPerson(bool ownView)
        {
            bool deathView = ownView && CinematicCamera;
            if (fullBodyMeshes != null)
                foreach (var mesh in fullBodyMeshes)
                    if (mesh != null)
                        mesh.shadowCastingMode = deathView || ownView && (mesh == headMesh || mesh == worldSkin)
                            ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            bool deviceView = ownView && phone != null && phone.HandsetVisible;
            if (firstPersonSkin != null) firstPersonSkin.forceRenderingOff = !ownView || deviceView || deathView && inspectHands<=.025f;
            if (firstPersonTorso != null) firstPersonTorso.forceRenderingOff = !deviceView || deathView;
        }

        void FrameLookDown()
        {
            var view = walker.eyes.transform;
            var at = new Vector3(cameraRest.x, view.localPosition.y, cameraRest.z);
            float down = Mathf.InverseLerp(.80f, .985f, -view.forward.y);
            float reach = Mathf.SmoothStep(0, .225f, down);
            // Tilt-dependent framing only shifts forward. The controller and seat own the camera height.
            if (reach > 0 && Physics.SphereCast(view.parent.TransformPoint(at), .035f, rig.forward,
                    out var hit, reach, ~0, QueryTriggerInteraction.Ignore))
                reach = Mathf.Max(0, hit.distance - .005f);
            at.z += reach;
            view.localPosition = at;
        }

        void LateUpdate()
        {
            if (walker==null||restRotations == null) return;
            float dt = Time.deltaTime;
            float settle = 1 - Mathf.Exp(-12 * dt);
            rig.localRotation = Quaternion.identity;
            rig.position = new Vector3(transform.position.x,
                walker.seated ? seatedFloorHeight : FloorHeight(), transform.position.z) - transform.forward * .070f;
            hips.localPosition = hipsRest;
            chest.localPosition = chestRestPosition;
            if (rightClavicle != null) rightClavicle.localPosition = clavicleRestPosition;
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = restRotations[i];

            if (keyedDeath)
            {
                ApplyKeyedDeath();
                return;
            }
            if (death > 0)
            {
                gaitReachDrop = 0;
                ApplyGripContours(0);
                ApplyFall();
                return;
            }

            var breathing = walker.breathing;
            float breath = breathing != null ? breathing.Sample : 0;
            if (breathing != null)
            {
                // Restore the local rest pose each frame above, so this never accumulates into drift.
                chest.position += rig.up * (breath * Mathf.Clamp(breathing.chestRise, 0, .02f));
                Tilt(chest, rig.right, -breath * Mathf.Clamp(breathing.chestPitch, 0, 2));
            }

            var localVelocity = transform.InverseTransformDirection(controller.enabled ? walker.GroundVelocity : Vector3.zero);
            movement = Vector3.Lerp(movement, walker.seated ? Vector3.zero : localVelocity, settle);
            crouch = walker.seated ? 0 : walker.CrouchAmount;
            sit = Mathf.Lerp(sit, walker.seated ? 1 : 0, settle);
            float speed = movement.magnitude;
            float gait = Mathf.Clamp01(speed / 1.45f) * (1 - sit);
            float cadence = GaitCadence(speed, walker.speed) * walker.GaitCadenceMultiplier;
            float previousPhase = phase;
            float advancedPhase = speed > .05f ? phase + dt * cadence : phase;
            phase = Mathf.Repeat(advancedPhase, 1);
            float running = Mathf.InverseLerp(walker.speed, walker.speed * 1.55f, speed);
            float uprightWalk = (1 - running) * (1 - crouch);
            if (walker.seated) seatedDrop = (leftEye.position.y + rightEye.position.y) * .5f - walker.eyes.transform.position.y;
            float postureDrop = .59f * crouch + seatedDrop * sit;
            float postureTilt = 17 * crouch + 4 * sit;
            if (phone == null) phone = walker.eyes.GetComponentInChildren<PhonePresentation>(true);
            float brace = phoneGrip != null && phone != null && phone.HandsetVisible
                ? Mathf.SmoothStep(0, 1, phone.Amount) : 0;
            Pose steadyClavicle = default;
            if (brace > 0 && rightClavicle != null)
            {
                // Keep the seated/crouched shoulder line while the torso moves underneath it.
                Quaternion lean = Quaternion.AngleAxis(postureTilt, rig.right);
                Vector3 at = spine.position + lean * (rightClavicle.position - spine.position);
                steadyClavicle = new Pose(at - rig.up * postureDrop - rig.forward * (.09f * crouch),
                    lean * rightClavicle.rotation);
            }
            float walkingBend = Mathf.Lerp(.028f, .010f, uprightWalk);
            float bend = postureDrop + (walkingBend * gait + .065f * running) * (1 - crouch);
            float gaitWave = Mathf.Sin(phase * Mathf.PI * 2);
            float counterSwing = Mathf.Cos(phase * Mathf.PI * 2);
            float bob = -Mathf.Cos(phase * Mathf.PI * 4) * .007f * gait;
            // Breathing is animated at the chest, with its own shared camera cycle.
            hips.position += rig.up * (-bend + bob) + rig.forward * (-.09f * crouch) - rig.right * (gaitWave * .007f * gait);
            Tilt(hips, rig.up, counterSwing * 2.1f * gait);
            Tilt(spine, rig.right, postureTilt + 2 * gait);
            Tilt(chest, rig.up, counterSwing * -3.4f * gait);
            float pitch = Mathf.DeltaAngle(0, walker.eyes.transform.localEulerAngles.x);
            Tilt(head, rig.right, Mathf.Clamp(pitch * .52f - 10 * crouch, -37, 37));
            if (!cinematicCamera)
            {
                FrameLookDown();
                walker.ApplyCameraBob(phase, dt);
            }

            PoseGaitLegs(speed,cadence,gait,running,uprightWalk,movement.normalized,settle);
            int landing = Mathf.FloorToInt(advancedPhase * 2);
            if (footsteps != null && landing != Mathf.FloorToInt(previousPhase * 2) &&
                controller.enabled && controller.isGrounded && !walker.seated &&
                walker.GroundVelocity.sqrMagnitude > .04f && !GameShell.Paused && !GameTransitions.Busy)
                footsteps.Plant((landing & 1) == 0 ? leftLeg.tip.position : rightLeg.tip.position, walker.IsCrouching, running > .55f);

            PoseGaitArms(counterSwing,gait,running,brace,steadyClavicle);
            if (phoneGrip != null && phone != null && phone.HandsetVisible)
                PosePhoneArm(brace);
            else
            {
                elbowClearanceAngle = 0;
                ApplyGripContours(0);
            }
        }

        internal void PoseDouble(float speed,float dt)
        {
            hips.localPosition=hipsRest;
            chest.localPosition=chestRestPosition;
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=restRotations[i];
            float gait=Mathf.Clamp01(speed/1.45f);
            float walkSpeed=InteractionScanner.Active?.GetComponent<AlleyWalker>()?.speed??1.55f;
            float cadence=GaitCadence(speed,walkSpeed);
            if(speed>.05f)phase=Mathf.Repeat(phase+dt*cadence,1);
            float wave=Mathf.Sin(phase*Mathf.PI*2);
            float swing=Mathf.Cos(phase*Mathf.PI*2);
            hips.position+=rig.up*((-.010f-.007f*Mathf.Cos(phase*Mathf.PI*4))*gait)-rig.right*(wave*.007f*gait);
            Tilt(hips,rig.up,swing*2.1f*gait);
            Tilt(spine,rig.right,2*gait);
            Tilt(chest,rig.up,-swing*3.4f*gait);
            PoseGaitLegs(speed,cadence,gait,0,1,Vector3.forward,1-Mathf.Exp(-12*dt));
            PoseGaitArms(swing,gait,0,0,default);
            if(doubleCallHandset!=null)PoseDoubleCall();
        }

        internal void HoldPhoneToEar(Transform handsetModel)
        {
            var animator=rig.GetComponentInChildren<Animator>();
            phoneGrip=Resources.Load<AkiPhoneGripPose>("Aki/Aki Phone Grip");
            if(handsetModel==null||phoneGrip==null||phoneGrip.fingerRotations?.Length!=AkiPhoneGripPose.JointCount)return;
            head=animator.GetBoneTransform(HumanBodyBones.Head);
            leftEye=animator.GetBoneTransform(HumanBodyBones.LeftEye);
            rightEye=animator.GetBoneTransform(HumanBodyBones.RightEye);
            if(head==null||leftEye==null||rightEye==null)return;
            rightFingers=new Transform[AkiPhoneGripPose.JointCount];
            for(int joint=0;joint<rightFingers.Length;joint++)
                rightFingers[joint]=animator.GetBoneTransform(HumanBodyBones.RightThumbProximal+joint);
            foreach(var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(renderer.name=="Aki_VisibleSkin")
                {
                    worldSkin=renderer;
                    worldGrip=new GripContours(renderer.sharedMesh);
                    break;
                }

            doubleCallHandset=Instantiate(handsetModel,rightArm.tip,false);
            doubleCallHandset.name="Replacement phone";
            var phoneInWrist=Quaternion.Inverse(phoneGrip.wristRotation);
            doubleCallHandset.SetLocalPositionAndRotation(phoneInWrist*-phoneGrip.wristPosition,phoneInWrist);
            PoseDouble(0,0);
        }

        void PoseDoubleCall()
        {
            // The earpiece is near the top of the upright phone, with its screen facing her ear.
            Tilt(head,rig.forward,-6);
            var rotation=Quaternion.AngleAxis(-25,rig.right)*Quaternion.LookRotation(rig.right,rig.up);
            var ear=(leftEye.position+rightEye.position)*.5f+rig.TransformVector(new Vector3(.104f,-.016f,-.056f));
            var handsetCentre=ear-rotation*new Vector3(0,.075f,-.005f)*AvatarWorldScale;
            var wrist=handsetCentre+rotation*phoneGrip.wristPosition*AvatarWorldScale;
            var wristRotation=rotation*phoneGrip.wristRotation;
            var neutralWrist=rightArm.tip.localRotation;
            Solve(rightArm,wrist,rig.TransformDirection(new Vector3(.24f,-1,.40f)));
            var forearmAim=wristRotation*Quaternion.Inverse(neutralWrist);
            var forearmAxis=rightArm.tip.position-rightArm.lower.position;
            rightArm.lower.rotation=Quaternion.FromToRotation(forearmAim*rightArm.tip.localPosition,forearmAxis)*forearmAim;
            rightArm.tip.rotation=wristRotation;
            ApplyFingerGrip(1);
            ApplyGripContours(1);
        }

        void PoseGaitLegs(float speed,float cadence,float gait,float running,float uprightWalk,Vector3 direction,float settle)
        {
            float legLength = Mathf.Min(LimbLength(leftLeg), LimbLength(rightLeg));
            float travel = Mathf.Min(speed / cadence * FootSupport * .5f, legLength * .53f) / rig.lossyScale.y;
            Pose leftStep = FootPlacement(leftLeg, leftFootFacing, phase, gait, travel, running, direction);
            Pose rightStep = FootPlacement(rightLeg, rightFootFacing, Mathf.Repeat(phase + .5f, 1), gait, travel, running, direction);
            float reachDrop = Mathf.Max(ExtensionDrop(leftLeg, leftStep.position), ExtensionDrop(rightLeg, rightStep.position));
            float maxReachDrop = Mathf.Lerp(.077f, .026f, uprightWalk);
            gaitReachDrop = Mathf.Lerp(gaitReachDrop, Mathf.Min(maxReachDrop, reachDrop) * gait, settle);
            hips.position -= rig.up * gaitReachDrop;
            float kneeTracking = gait * (1 - crouch);
            PoseLeg(leftLeg, SoftenAnkleReach(leftLeg, leftStep, gait, uprightWalk), kneeTracking, uprightWalk);
            PoseLeg(rightLeg, SoftenAnkleReach(rightLeg, rightStep, gait, uprightWalk), kneeTracking, uprightWalk);
        }

        void PoseGaitArms(float counterSwing,float gait,float running,float brace,Pose steadyClavicle)
        {
            float armSwing = counterSwing * gait * Mathf.Lerp(.078f, .152f, running);
            PoseRestingArm(leftArm, leftLeg, leftPalmInWrist, -armSwing);
            if (brace > 0 && rightClavicle != null)
                rightClavicle.SetPositionAndRotation(Vector3.Lerp(rightClavicle.position, steadyClavicle.position, brace),
                    Quaternion.Slerp(rightClavicle.rotation, steadyClavicle.rotation, brace));
            PoseRestingArm(rightArm, rightLeg, rightPalmInWrist, armSwing * (1 - brace));
        }

        Pose FootPlacement(Limb leg, Quaternion facing, float cycle, float gait, float travel, float running, Vector3 direction)
        {
            float side = Mathf.Sign(leg.restTip.x);
            float support = Mathf.InverseLerp(0, FootSupport, cycle);
            float swing = Mathf.InverseLerp(FootSupport, 1, cycle);
            bool planted = cycle < FootSupport;
            float stride = planted ? Mathf.Lerp(1, -1, PlantedTravel(support)) : Mathf.SmoothStep(-1, 1, swing);
            Vector3 foot = leg.restTip + direction * (stride * travel * gait);
            float width = Mathf.Lerp(.089f, .085f, gait) + .025f * sit + .013f * crouch;
            float lateralStep = Mathf.Clamp(side * (foot.x - leg.restTip.x), -.027f, .068f);
            foot.x = side * (width + lateralStep);
            float anklePitch = planted
                ? Mathf.Lerp(-7, 0, Mathf.SmoothStep(0, 1, support / .22f))
                    + Mathf.SmoothStep(0, 12, Mathf.InverseLerp(.75f, 1, support))
                : Mathf.SmoothStep(12, -7, swing);
            anklePitch *= gait * Mathf.Lerp(.35f, 1, Mathf.Abs(direction.z));
            foot.z += .33f * sit;
            float lift = Mathf.Sin(swing * Mathf.PI);
            lift *= lift;
            float walkClearance = .032f * lift * Mathf.Lerp(1.24f, .76f, swing);
            float runClearance = .100f * lift;
            float swingHeight = Mathf.Lerp(walkClearance, runClearance, running);
            float soleClearance = Mathf.Sin(Mathf.Abs(anklePitch) * Mathf.Deg2Rad) * (anklePitch > 0 ? .112f : .045f);
            foot.y += swingHeight * gait + soleClearance;
            // The boot mesh tapers inward relative to the toe bone, so its visible centerline needs a small correction.
            Quaternion bootHeading = rig.rotation * Quaternion.AngleAxis(side * 5.5f * gait, Vector3.up);
            return new Pose(rig.TransformPoint(foot), bootHeading * Quaternion.AngleAxis(anklePitch, Vector3.right) * facing);
        }

        // Slow the foot near lift-off and touchdown while keeping a steady sweep during stance.
        static float PlantedTravel(float support)
        {
            const float edge = .12f;
            float half = Mathf.Min(support, 1 - support);
            float progress = half < edge ? half * half / (2 * edge) : half - edge * .5f;
            progress /= 1 - edge;
            return support <= .5f ? progress : 1 - progress;
        }

        static float LimbLength(Limb limb) =>
            Vector3.Distance(limb.upper.position, limb.lower.position) + Vector3.Distance(limb.lower.position, limb.tip.position);

        float ExtensionDrop(Limb leg, Vector3 target)
        {
            Vector3 reach = target - leg.upper.position;
            float length = LimbLength(leg) * .984f;
            float horizontal = Vector3.ProjectOnPlane(reach, rig.up).sqrMagnitude;
            float height = Mathf.Sqrt(Mathf.Max(0, length * length - horizontal));
            return Mathf.Max(0, -Vector3.Dot(reach, rig.up) - height);
        }

        Pose SoftenAnkleReach(Limb leg, Pose foot, float gait, float uprightWalk)
        {
            if (gait <= 0) return foot;

            Vector3 offset = foot.position - leg.upper.position;
            float vertical = Vector3.Dot(offset, rig.up);
            Vector3 horizontal = offset - rig.up * vertical;
            float reach = LimbLength(leg) * Mathf.Lerp(.987f, .995f, uprightWalk);
            float height = Mathf.Sign(vertical) * SoftenReach(Mathf.Abs(vertical), reach, Mathf.Lerp(.012f, .008f, uprightWalk));
            float floorReach = Mathf.Sqrt(Mathf.Max(0, reach * reach - height * height));
            float distance = horizontal.magnitude;
            Vector3 adjusted = leg.upper.position + rig.up * height +
                horizontal * (SoftenReach(distance, floorReach, Mathf.Lerp(.075f, .048f, uprightWalk)) / Mathf.Max(.0001f, distance));
            foot.position = Vector3.Lerp(foot.position, adjusted, gait);
            return foot;
        }

        static float SoftenReach(float distance, float limit, float width)
        {
            if (limit <= .0001f) return 0;
            float fade = Mathf.Min(width, limit * .5f);
            float start = limit - fade;
            if (distance <= start) return distance;
            return start + fade * (1 - Mathf.Exp(-(distance - start) / fade));
        }

        void PoseLeg(Limb leg, Pose foot, float tracking, float uprightWalk)
        {
            FindReach(leg, foot.position, out Vector3 axis, out Vector3 center, out float radius, out Vector3 ankle);
            Vector3 originalPole = rig.forward - rig.right * (Mathf.Sign(leg.restTip.x) * .045f);
            Vector3 bend = Vector3.ProjectOnPlane(originalPole, axis).normalized;
            if (tracking > .001f)
            {
                Vector3 sideways = Vector3.ProjectOnPlane(rig.right, axis);
                Vector3 sagittal = Vector3.Cross(axis, sideways).normalized;
                // Guide the joint toward its own shoe instead of letting hip width set the swing plane.
                Vector3 track = Vector3.Lerp(leg.upper.position, ankle, .68f);
                float side = Vector3.Dot(track - center, rig.right);
                float amount = Mathf.Clamp(side / Mathf.Max(.001f, radius * sideways.magnitude), -.46f, .46f);
                Vector3 guided = sagittal * Mathf.Sqrt(1 - amount * amount) + sideways.normalized * amount;
                float flex = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.020f, .075f, radius));
                // During upright walking, flex in the plane through the hip and ankle without a sideways knee bend.
                Vector3 walkingPlane = Vector3.Slerp(guided, sagittal, uprightWalk);
                bend = Vector3.Slerp(bend, walkingPlane, tracking * Mathf.Lerp(flex, 1, uprightWalk));
            }
            Vector3 knee = center + bend * radius;
            AimLimb(leg, knee, ankle);
            if (tracking > .001f)
            {
                // Keep thigh and shin roll aligned with the kneecap as the hip and ankle move.
                Vector3 thigh = knee - leg.upper.position;
                Vector3 shin = ankle - knee;
                var thighFrame = Quaternion.LookRotation(thigh, rig.forward);
                var shinFrame = Quaternion.LookRotation(shin, rig.forward);
                leg.upper.rotation = Quaternion.Slerp(leg.upper.rotation, thighFrame * leg.upperInKneeFrame, tracking);
                leg.lower.rotation = Quaternion.Slerp(leg.lower.rotation, shinFrame * leg.lowerInKneeFrame, tracking);
            }
            leg.tip.rotation = foot.rotation;
        }

        void PoseRestingArm(Limb arm, Limb nearLeg, Quaternion palmInWrist, float swing)
        {
            Vector3 shoulder = rig.InverseTransformPoint(arm.upper.position);
            float side = Mathf.Sign(shoulder.x);
            Vector3 hip = rig.InverseTransformPoint(nearLeg.upper.position);
            Vector3 knee = rig.InverseTransformPoint(nearLeg.lower.position);
            Vector3 wrist = shoulder + new Vector3(0, -.426f + Mathf.Max(0, swing) * .22f + .135f * sit, .011f + swing + .20f * sit);
            float thighSide = Mathf.Max(side * hip.x, side * knee.x);
            wrist.x = side * Mathf.Max(.216f, thighSide + .096f);
            Vector3 pole = rig.TransformDirection(new Vector3(side * .52f, -.24f, -.80f));
            Solve(arm, rig.TransformPoint(wrist), pole);
            Vector3 relaxed = (arm.tip.position - arm.lower.position).normalized - rig.up * .5f;
            var palm = Quaternion.LookRotation(relaxed, rig.forward);
            arm.tip.rotation = palm * Quaternion.Inverse(palmInWrist);
        }

        void PosePhoneArm(float brace)
        {
            Transform handset = phone.visual;
            Vector3 wrist = handset.position + handset.rotation * phoneGrip.wristPosition;
            float lift = phone.FlashlightActive ? 1 : Mathf.SmoothStep(0, 1, phone.Amount * 3.2f);
            // Raise and orient the forearm as a unit, carrying the relaxed wrist with it.
            Quaternion palmAim = handset.rotation * phoneGrip.wristRotation;
            Quaternion wristInForearm = Quaternion.Slerp(rightArm.tip.localRotation, relaxedRightWrist, brace);
            Quaternion forearmAim = palmAim * Quaternion.Inverse(wristInForearm);
            Vector3 plannedAxis = forearmAim * rightArm.tip.localPosition;
            float forearmLength = Vector3.Distance(rightArm.tip.position, rightArm.lower.position);
            Vector3 elbow = wrist - plannedAxis.normalized * forearmLength;
            Vector3 elbowGuide = (elbow - rightArm.upper.position).normalized;
            Vector3 relaxedGuide = rig.TransformDirection(new Vector3(.52f, -.24f, -.80f)).normalized;
            Vector3 target = Vector3.Lerp(rightArm.tip.position, wrist, lift);
            FindReach(rightArm, target, out Vector3 axis, out Vector3 center, out float radius, out Vector3 end);
            Vector3 bend = Vector3.ProjectOnPlane(Vector3.Slerp(relaxedGuide, elbowGuide, lift), axis).normalized;
            elbowClearanceAngle = brace > 0 ? ClearPhoneElbow(axis, center, bend * radius, end) : 0;
            AimLimb(rightArm, center + Quaternion.AngleAxis(elbowClearanceAngle, axis) * (bend * radius), end);
            Vector3 raisedAxis = rightArm.tip.position - rightArm.lower.position;
            Vector3 upperAxis = rightArm.lower.position - rightArm.upper.position;
            if (Vector3.Cross(upperAxis.normalized, raisedAxis.normalized).sqrMagnitude > .001f)
            {
                // Let the upper arm turn at the shoulder so the elbow flexes across its crease.
                Quaternion lowerRotation = rightArm.lower.rotation;
                Quaternion aligned = Quaternion.LookRotation(upperAxis, raisedAxis) * upperArmInElbowPlane;
                rightArm.upper.rotation = Quaternion.Slerp(rightArm.upper.rotation, aligned, brace);
                rightArm.lower.rotation = lowerRotation;
            }
            Quaternion raisedForearm = Quaternion.FromToRotation(plannedAxis, raisedAxis) * forearmAim;
            rightArm.lower.rotation = Quaternion.Slerp(rightArm.lower.rotation, raisedForearm, lift);
            // The forearm supplies the roll. Settle the palm against the case as the fingers close.
            rightArm.tip.rotation = Quaternion.Slerp(rightArm.tip.rotation, palmAim, lift);
            ApplyFingerGrip(lift);
            ApplyGripContours(lift);
        }

        void ApplyFingerGrip(float lift)
        {
            for (int joint = 0; joint < rightFingers.Length; joint++)
                if (rightFingers[joint] != null)
                    rightFingers[joint].localRotation = Quaternion.Slerp(rightFingers[joint].localRotation, phoneGrip.fingerRotations[joint], lift);
        }

        void BindGripContours()
        {
            worldGrip = new GripContours(worldSkin.sharedMesh);
            firstPersonGrip = new GripContours(firstPersonSkin.sharedMesh);
        }

        void ApplyGripContours(float lift)
        {
            Vector3 weights = Vector3.zero;
            if (lift > 0)
            {
                float flex = Vector3.Angle(rightArm.lower.position - rightArm.upper.position,
                    rightArm.tip.position - rightArm.lower.position);
                // Angles of the three corrective sculpts, measured on Aki's posed skeleton.
                float bend = Mathf.InverseLerp(72, 108, flex);
                float fold = Mathf.InverseLerp(108, 134, flex);
                weights = new Vector3(1 - bend, bend - fold, fold) * (100 * lift);
            }
            if (weights == contourWeights) return;
            contourWeights = weights;
            if (worldSkin != null) worldGrip.Apply(worldSkin, weights);
            if (firstPersonSkin != null) firstPersonGrip.Apply(firstPersonSkin, weights);
        }

        float ClearPhoneElbow(Vector3 axis, Vector3 center, Vector3 offset, Vector3 wrist)
        {
            // Swivel around the shoulder-to-wrist line only as far as nearby scenery requires.
            const float forearmRadius = .032f, upperArmRadius = .046f;
            Vector3 shoulder = rightArm.upper.position;
            float wristTrim = forearmRadius, shoulderTrim = upperArmRadius;
            bool Fits(float angle)
            {
                Vector3 elbow = center + Quaternion.AngleAxis(angle, axis) * offset;
                return !ArmOverlapsWorld(elbow, Vector3.MoveTowards(wrist, elbow, wristTrim), forearmRadius) &&
                       !ArmOverlapsWorld(elbow, Vector3.MoveTowards(shoulder, elbow, shoulderTrim), upperArmRadius);
            }

            float preferred = Mathf.MoveTowards(elbowClearanceAngle, 0, 150f * Time.deltaTime);
            if (Fits(preferred)) return preferred;
            // A fixed joint against a surface cannot be freed by swiveling the elbow.
            // In that case solve clearance for the movable part of that limb.
            if (ArmOverlapsWorld(wrist, wrist, forearmRadius)) wristTrim = forearmRadius * 2.5f;
            if (ArmOverlapsWorld(shoulder, shoulder, upperArmRadius)) shoulderTrim = upperArmRadius * 2.5f;
            if ((wristTrim > forearmRadius || shoulderTrim > upperArmRadius) && Fits(preferred)) return preferred;
            if (preferred != elbowClearanceAngle && Fits(elbowClearanceAngle)) return elbowClearanceAngle;

            float down = Mathf.Sign(Vector3.Dot(Vector3.Cross(axis, offset), -rig.up));
            for (int step = 1; step <= 8; step++)
            {
                for (int side = 1; side >= -1; side -= 2)
                {
                    float candidate = elbowClearanceAngle + side * down * step * 10f;
                    if (Mathf.Abs(candidate) > 80f || !Fits(candidate)) continue;
                    float halfway = (candidate + elbowClearanceAngle) * .5f;
                    return Fits(halfway) ? halfway : candidate;
                }
            }
            return elbowClearanceAngle;
        }

        bool ArmOverlapsWorld(Vector3 from, Vector3 to, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(from, to, radius, armObstacles,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!armObstacles[i].transform.IsChildOf(walker.transform)) return true;
            return count == armObstacles.Length;
        }

        internal void SetCinematicCamera(bool active)
        {
            cinematicCamera=active;
            if(!active)
            {
                keyedDeath=false;
                externalDeathCamera=false;
                deathClip=null;
                InspectHands(0,0,0,null);
            }
            if(active)
            {
                deathEyeOffset=rig.InverseTransformVector(walker.eyes.transform.position-(leftEye.position+rightEye.position)*.5f);
                deathLeftFoot=leftLeg.tip.position;
                deathRightFoot=rightLeg.tip.position;
            }
        }

        // The hallway infection uses the same continuous forearm and finger skin as walking.
        internal void InspectHands(float raise,float left,float right,Material infection,float spread=0)
        {
            if(firstPersonSkin==null)return;
            inspectHands=raise;
            inspectLeft=left;
            inspectRight=right;
            infectionSpread=spread;
            if(raise>.025f&&ordinaryArmSkin==null&&infection!=null)
            {
                ordinaryArmSkin=firstPersonSkin.sharedMaterials;
                var infected=(Material[])ordinaryArmSkin.Clone();
                for(int i=0;i<infected.Length;i++)
                    if(infected[i]!=null&&infected[i].name.Contains("Skin"))infected[i]=infection;
                firstPersonSkin.sharedMaterials=infected;
                armInk??=new MaterialPropertyBlock();
            }
            else if(raise<=.025f&&ordinaryArmSkin!=null)
            {
                firstPersonSkin.sharedMaterials=ordinaryArmSkin;
                firstPersonSkin.SetPropertyBlock(null);
                ordinaryArmSkin=null;
            }
        }

        void RaiseHands()
        {
            var view=walker.eyes.transform;
            Inspect(leftArm,leftPalmInWrist,-1,inspectLeft);
            Inspect(rightArm,rightPalmInWrist,1,inspectRight);
            if(ordinaryArmSkin!=null)
            {
                armInk.SetVector("_LeftWrist",new Vector4(leftArm.tip.position.x,leftArm.tip.position.y,leftArm.tip.position.z,1));
                armInk.SetVector("_RightWrist",rightArm.tip.position);
                armInk.SetFloat("_HandInfection",infectionSpread);
                firstPersonSkin.SetPropertyBlock(armInk);
            }

            void Inspect(Limb arm,Quaternion palm,float side,float focus)
            {
                var wrist=view.TransformPoint(new Vector3(side*(.18f-.045f*focus),-.16f+.05f*focus,.41f));
                var elbow=rig.right*side*.48f-Vector3.up;
                Solve(arm,Vector3.Lerp(arm.tip.position,wrist,inspectHands),elbow);
                var fingers=view.up+view.forward*.35f-view.right*side*.28f;
                arm.tip.rotation=Quaternion.Slerp(arm.tip.rotation,
                    Quaternion.LookRotation(fingers,-side*view.right)*Quaternion.Inverse(palm),inspectHands);
            }
        }

        internal Transform CinematicRig=>rig;
        internal Vector3 CinematicEyes=>(leftEye.position+rightEye.position)*.5f;
        internal Vector3 CinematicChest=>chest.position;
        internal Vector3 CinematicHips=>hips.position;
        internal void SetExternalDeathCamera(bool external)=>externalDeathCamera=external;
        internal void SetKeyedDeath(DeathKey pose,Vector3 worldOffset,bool external,float ground,bool floorContact,Vector3? braceTarget,
            AnimationClip clip,float clipTime,AnimationClip release=null,float blend=0)
        {
            keyedPose=pose;
            deathWorldOffset=worldOffset;
            externalDeathCamera=external;
            deathGround=ground;
            deathFloorContact=floorContact;
            deathBraceTarget=braceTarget;
            deathClip=clip;
            deathClipTime=clipTime;
            releaseClip=release;
            releaseWeight=blend;
            keyedDeath=true;
        }

        void ApplyKeyedDeath()
        {
            gaitReachDrop=0;
            ApplyGripContours(0);
            rig.position+=deathWorldOffset;
            Vector3 pivot=hips.position;
            rig.rotation*=Quaternion.Euler(keyedPose.rotation);
            rig.position+=pivot-hips.position;
            if(deathClip!=null)
            {
                deathClip.SampleAnimation(rig.gameObject,deathClip.length*Mathf.Clamp01(deathClipTime));
                if(releaseClip!=null&&releaseWeight>0)
                {
                    heldPose??=new Quaternion[bones.Length];
                    for(int i=0;i<bones.Length;i++)heldPose[i]=bones[i].localRotation;
                    Vector3 lift=hips.localPosition;
                    releaseClip.SampleAnimation(rig.gameObject,releaseClip.length*Mathf.Lerp(.42f,.96f,releaseWeight));
                    float w=Mathf.SmoothStep(0,1,releaseWeight);
                    for(int i=0;i<bones.Length;i++)
                        bones[i].localRotation=Quaternion.Slerp(heldPose[i],bones[i].localRotation,w);
                    hips.localPosition=Vector3.Lerp(lift,hips.localPosition,w);
                }
                ApplyDeathContact();
                if(inspectHands>.025f)RaiseHands();
                return;
            }
            Tilt(spine,rig.right,-keyedPose.arch*.62f);
            Tilt(chest,rig.right,-keyedPose.arch*.38f);
            Tilt(chest,rig.forward,keyedPose.rotation.z*.24f);
            Tilt(spine,rig.up,keyedPose.twist*.35f);
            Tilt(chest,rig.up,keyedPose.twist*.68f);
            Tilt(head,rig.up,-keyedPose.twist*.44f);
            Tilt(head,rig.right,keyedPose.arch*.54f);
            Tilt(head,rig.forward,-keyedPose.rotation.z*.24f);
            PoseRestingArm(leftArm,leftLeg,leftPalmInWrist,0);
            PoseRestingArm(rightArm,rightLeg,rightPalmInWrist,0);
            float asymmetric=keyedPose.asymmetry;
            float leftEffort=Mathf.Clamp01((asymmetric+18)/36);
            float rightEffort=1-leftEffort;
            float relaxedAfterImpact=1-Mathf.InverseLerp(27,74,Mathf.Abs(keyedPose.rotation.x)+.46f*Mathf.Abs(keyedPose.rotation.z));
            float reach=Mathf.Clamp01(keyedPose.reach/90)*relaxedAfterImpact;
            PoseDeathArm(leftArm,leftEffort*reach,-1);
            PoseDeathArm(rightArm,rightEffort*reach,1);
            Tilt(leftLeg.upper,rig.right,-keyedPose.knees*.62f);
            Tilt(rightLeg.upper,rig.right,-keyedPose.knees*.48f);
            Tilt(leftLeg.lower,rig.right,Mathf.Min(118,keyedPose.knees+Mathf.Abs(asymmetric)*.25f));
            Tilt(rightLeg.lower,rig.right,Mathf.Min(118,keyedPose.knees*.82f+Mathf.Abs(asymmetric)*.12f));
            ApplyDeathContact();
        }

        void PoseDeathArm(Limb arm,float effort,float side)
        {
            // A recoil stays below shoulder height. The independent brace solves contact separately.
            Tilt(arm.upper,rig.right,-26*effort);
            Tilt(arm.upper,rig.forward,side*7*effort);
            Tilt(arm.lower,rig.right,-32*effort);
        }

        void ApplyDeathContact()
        {
            if(deathFloorContact)
            {
                float tilt=Mathf.Max(Mathf.Abs(keyedPose.rotation.x),Mathf.Abs(keyedPose.rotation.z));
                float planted=deathClip!=null?1-Mathf.InverseLerp(.02f,.19f,deathClipTime):
                    1-Mathf.InverseLerp(.045f,.30f,deathWorldOffset.magnitude);
                planted*=1-Mathf.InverseLerp(10,38,tilt);
                if(planted>.001f)
                {
                    PlantDeathFoot(leftLeg,deathLeftFoot,leftFootFacing,planted);
                    PlantDeathFoot(rightLeg,deathRightFoot,rightFootFacing,planted);
                }
                float lowest=Mathf.Min(hips.position.y-.14f,chest.position.y-.135f,head.position.y-.105f,
                    leftLeg.lower.position.y-.065f,rightLeg.lower.position.y-.065f,
                    leftArm.upper.position.y-.078f,rightArm.upper.position.y-.078f);
                float lift=Mathf.Clamp(deathGround-lowest,0,.42f);
                if(deathClip!=null&&deathClipTime>.48f)
                {
                    float boot=Mathf.Min(leftLeg.tip.position.y,rightLeg.tip.position.y)-.065f;
                    if(boot<deathGround)
                    {
                        for(int i=0;i<2;i++)
                        {
                            var leg=i==0?leftLeg:rightLeg;
                            var foot=leg.tip.position;
                            if(foot.y>=deathGround+.074f)continue;
                            var rotation=leg.tip.rotation;
                            foot.y=deathGround+.074f;
                            Solve(leg,foot,leg.lower.position-leg.upper.position);
                            leg.tip.rotation=rotation;
                        }
                    }
                }
                rig.position+=Vector3.up*lift;
            }
            if(deathBraceTarget.HasValue&&keyedPose.brace>.001f)
                ReachDeathBrace(rightArm,deathBraceTarget.Value,keyedPose.brace);
        }

        void PlantDeathFoot(Limb leg,Vector3 point,Quaternion facing,float weight)
        {
            var raisedFoot=leg.tip.rotation;
            Solve(leg,Vector3.Lerp(leg.tip.position,point,weight),transform.forward);
            leg.tip.rotation=Quaternion.Slerp(raisedFoot,transform.rotation*facing,weight);
        }

        void ReachDeathBrace(Limb arm,Vector3 target,float weight)
        {
            var hand=Vector3.Lerp(arm.tip.position,target,weight);
            var travel=hand-arm.upper.position;
            if(travel.sqrMagnitude>.001f&&Physics.SphereCast(arm.upper.position,.035f,travel.normalized,out var hit,
                travel.magnitude,~0,QueryTriggerInteraction.Ignore)&&!hit.transform.IsChildOf(transform))
                hand=hit.point+hit.normal*.045f;
            var wrist=arm.tip.rotation;
            Solve(arm,hand,transform.right*.65f-Vector3.up*.35f);
            var forearm=arm.tip.position-arm.lower.position;
            if(forearm.sqrMagnitude>.001f)
                arm.tip.rotation=Quaternion.Slerp(wrist,Quaternion.LookRotation(forearm,transform.right)*
                    Quaternion.Inverse(rightPalmInWrist),weight*.72f);
        }

        public void SetDeathPose(float progress)
        {
            if (progress > 0 && death <= 0)
            {
                deathFloorHeight = walker.seated ? seatedFloorHeight : FloorHeight(true);
                var origin=transform.position+Vector3.up*.35f;
                DeathLeanSide=1;
                deathSideTravel=.25f;
                if(Physics.Raycast(origin,rig.right,out var rightWall,.67f,~0,QueryTriggerInteraction.Ignore))
                {
                    if(!Physics.Raycast(origin,-rig.right,out var leftWall,.67f,~0,QueryTriggerInteraction.Ignore))
                        DeathLeanSide=-1;
                    else
                    {
                        if(leftWall.distance>rightWall.distance)DeathLeanSide=-1;
                        deathSideTravel=Mathf.Clamp(Mathf.Max(rightWall.distance,leftWall.distance)-.26f,.03f,.22f);
                    }
                }
            }
            death = Mathf.Clamp01(progress);
        }

        internal void SetSeatFloor(Vector3 standingPoint) => seatedFloorHeight = SampleFloor(standingPoint);

        float FloorHeight(bool includeAirborne = false)
        {
            float bottom = transform.position.y + capsuleBottom;
            if (!includeAirborne && (!controller.enabled || !controller.isGrounded)) return bottom;
            return SampleFloor(transform.position + Vector3.up * capsuleBottom);
        }

        static float SampleFloor(Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * .24f, Vector3.down, out var hit, .55f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .55f)
                return hit.point.y;
            return point.y;
        }

        void ApplyFall()
        {
            rig.position=new Vector3(rig.position.x,deathFloorHeight,rig.position.z);
            float buckle=FallStage(.02f,.60f);
            float giveWay=FallStage(.63f,1);
            float ontoFloor=FallStage(.73f,1);
            float pitch=buckle*23+giveWay*34;
            float side=DeathLeanSide;
            hips.position+=rig.TransformVector(new Vector3(-.028f*buckle+side*deathSideTravel*ontoFloor,
                -.39f*buckle-.04f*giveWay-.22f*ontoFloor,.051f*buckle+.055f*giveWay+.05f*ontoFloor));
            Tilt(hips,rig.right,pitch*.48f);
            Tilt(spine,rig.right,pitch*.39f);
            Tilt(chest,rig.right,pitch*.13f);
            Tilt(chest,rig.forward,-3*buckle+7*giveWay);
            Tilt(hips,rig.forward,-side*52*ontoFloor);
            Tilt(spine,rig.forward,-side*23*ontoFloor);
            Tilt(chest,rig.forward,-side*14*ontoFloor);
            Tilt(head,rig.right,-pitch*.27f);
            Tilt(head,rig.forward,side*9*ontoFloor);

            PoseKneelingLeg(leftLeg,leftFootFacing,FallStage(.05f,.52f),-.30f,ontoFloor);
            PoseKneelingLeg(rightLeg,rightFootFacing,FallStage(.15f,.63f),-.37f,ontoFloor);
            // Re-solve if the inside knee would sink below the sampled floor.
            float kneeFloor=deathFloorHeight+rig.lossyScale.y*.075f;
            float lift=kneeFloor-Mathf.Min(leftLeg.lower.position.y,rightLeg.lower.position.y);
            if(lift>0)
            {
                hips.position+=rig.up*lift;
                PoseKneelingLeg(leftLeg,leftFootFacing,FallStage(.05f,.52f),-.30f,ontoFloor);
                PoseKneelingLeg(rightLeg,rightFootFacing,FallStage(.15f,.63f),-.37f,ontoFloor);
            }

            float brace=FallStage(.22f,.60f);
            PoseRestingArm(leftArm,leftLeg,leftPalmInWrist,-.04f*buckle);
            PoseRestingArm(rightArm,rightLeg,rightPalmInWrist,.05f*buckle);
            BraceOnFloor(rightArm,rightPalmInWrist,Vector3.Lerp(new Vector3(.23f,.23f,.27f),
                new Vector3(.24f+side*.22f*ontoFloor,.075f,.32f+.16f*ontoFloor),giveWay),brace);
            BraceOnFloor(leftArm,leftPalmInWrist,Vector3.Lerp(new Vector3(-.23f,.23f,.19f),
                new Vector3(-.23f+side*.16f*ontoFloor,.095f,.28f+.22f*ontoFloor),giveWay),brace*Mathf.Lerp(.47f,1,giveWay));

            if(cinematicCamera&&!externalDeathCamera)
            {
                var view=walker.eyes.transform;
                var desired=(leftEye.position+rightEye.position)*.5f+rig.TransformVector(deathEyeOffset)-rig.up*(.07f*ontoFloor);
                desired.y=Mathf.Max(deathFloorHeight+.16f,desired.y);
                var offset=desired-view.position;
                if(offset.sqrMagnitude>.000001f && Physics.SphereCast(view.position,.047f,offset.normalized,
                    out var hit,offset.magnitude,~0,QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
                    desired=view.position+offset.normalized*Mathf.Max(0,hit.distance-.006f);
                view.position=desired;
            }
        }

        float FallStage(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,death));

        void PoseKneelingLeg(Limb leg,Quaternion facing,float bend,float slide,float ontoFloor)
        {
            var target=leg.restTip+new Vector3(Mathf.Sign(leg.restTip.x)*.022f,.043f,slide)*bend;
            target+=new Vector3(DeathLeanSide*.24f,-.039f,.052f)*ontoFloor;
            Solve(leg,rig.TransformPoint(target),rig.forward+rig.right*DeathLeanSide*.54f*ontoFloor);
            leg.tip.rotation=Quaternion.AngleAxis(-DeathLeanSide*27*ontoFloor,rig.forward)*
                Quaternion.AngleAxis(31*bend*(1-ontoFloor),rig.right)*rig.rotation*facing;
        }

        void BraceOnFloor(Limb arm,Quaternion palmInWrist,Vector3 target,float amount)
        {
            var point=rig.TransformPoint(target);
            var delta=point-arm.upper.position;
            if(Physics.SphereCast(arm.upper.position,.045f,delta.normalized,out var wall,delta.magnitude,
                ~0,QueryTriggerInteraction.Ignore)&&!wall.transform.IsChildOf(transform))
                point=arm.upper.position+delta.normalized*Mathf.Max(.1f,wall.distance-.02f);
            var restingRotation=arm.tip.rotation;
            Solve(arm,Vector3.Lerp(arm.tip.position,point,amount),rig.right*Mathf.Sign(arm.restTip.x)-rig.up*.4f);
            var support=Quaternion.LookRotation(rig.forward-rig.up*.13f,rig.right*Mathf.Sign(arm.restTip.x));
            arm.tip.rotation=Quaternion.Slerp(restingRotation,support*Quaternion.Inverse(palmInWrist),amount);
        }

        static void Tilt(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        static void Solve(Limb limb, Vector3 target, Vector3 bendDirection)
        {
            FindReach(limb, target, out Vector3 axis, out Vector3 center, out float radius, out Vector3 end);
            Vector3 bend = Vector3.ProjectOnPlane(bendDirection, axis).normalized;
            AimLimb(limb, center + bend * radius, end);
        }

        static void FindReach(Limb limb, Vector3 target, out Vector3 axis, out Vector3 center, out float radius, out Vector3 end)
        {
            Vector3 start = limb.upper.position;
            float upperLength = Vector3.Distance(start, limb.lower.position);
            float lowerLength = Vector3.Distance(limb.lower.position, limb.tip.position);
            Vector3 reach = target - start;
            axis = reach.normalized;
            float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f, upperLength + lowerLength - .001f);
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            center = start + axis * along;
            radius = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
            end = start + axis * distance;
        }

        static void AimLimb(Limb limb, Vector3 joint, Vector3 end)
        {
            Vector3 start = limb.upper.position;
            limb.upper.rotation = Quaternion.FromToRotation(limb.lower.position - start, joint - start) * limb.upper.rotation;
            limb.lower.rotation = Quaternion.FromToRotation(limb.tip.position - limb.lower.position,
                end - limb.lower.position) * limb.lower.rotation;
        }
    }
}
