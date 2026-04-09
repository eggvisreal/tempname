using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Platformer.Gameplay;
using static Platformer.Core.Simulation;
using Platformer.Model;
using Platformer.Core;
using UnityEngine.InputSystem;

namespace Platformer.Mechanics
{
    public class PlayerController : KinematicObject
    {
        public AudioClip jumpAudio;
        public AudioClip respawnAudio;
        public AudioClip ouchAudio;

        public float maxSpeed = 7;
        public float jumpTakeOffSpeed = 7;

        public JumpState jumpState = JumpState.Grounded;
        private bool stopJump;

        /*internal new*/ public Collider2D collider2d;
        /*internal new*/ public AudioSource audioSource;
        public Health health;
        public bool controlEnabled = true;

        [Header("=== CELESTE DASH ===")]
        public float dashSpeed = 26f;
        public float dashDuration = 0.13f;
        public float dashCooldown = 0.75f;

        private bool isDashing;
        private float dashTimer;
        private float cooldownTimer;
        private bool canDash = true;
        private Vector2 dashDir;

        bool jump;
        Vector2 move;
        SpriteRenderer spriteRenderer;
        internal Animator animator;
        readonly PlatformerModel model = Simulation.GetModel<PlatformerModel>();

        private InputAction m_MoveAction;
        private InputAction m_JumpAction;
        private InputAction m_DashAction;

        public Bounds Bounds => collider2d.bounds;

        void Awake()
        {
            health = GetComponent<Health>();
            audioSource = GetComponent<AudioSource>();
            collider2d = GetComponent<Collider2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            animator = GetComponent<Animator>();

            var playerActions = InputSystem.actions.FindActionMap("Player");
            if (playerActions != null)
            {
                m_MoveAction = playerActions.FindAction("Move");
                m_JumpAction = playerActions.FindAction("Jump");
                m_DashAction = playerActions.FindAction("Dash");
            }

            m_MoveAction?.Enable();
            m_JumpAction?.Enable();
            m_DashAction?.Enable();
        }

        protected override void OnDisable()
        {
            m_MoveAction?.Disable();
            m_JumpAction?.Disable();
            m_DashAction?.Disable();
            base.OnDisable();
        }

        protected override void Update()
        {
            if (controlEnabled)
            {
                move.x = m_MoveAction?.ReadValue<Vector2>().x ?? 0f;

                // === DASH ===
                if (m_DashAction != null && m_DashAction.WasPressedThisFrame() && canDash && !isDashing)
                {
                    Vector2 aim = m_MoveAction?.ReadValue<Vector2>() ?? Vector2.right;

                    if (aim.sqrMagnitude < 0.01f)
                        aim = new Vector2(spriteRenderer.flipX ? -1f : 1f, 0f);

                    dashDir = aim.normalized;
                    isDashing = true;
                    dashTimer = dashDuration;
                    canDash = false;
                }

                // === JUMP (Fixed height - no early cut-off) ===
                if (jumpState == JumpState.Grounded && m_JumpAction != null && m_JumpAction.WasPressedThisFrame())
                {
                    jumpState = JumpState.PrepareToJump;
                }
                // Removed the WasReleasedThisFrame block that caused short jumps
            }
            else
            {
                move.x = 0;
            }

            // Dash timers
            if (isDashing)
            {
                dashTimer -= Time.deltaTime;
                if (dashTimer <= 0f)
                {
                    isDashing = false;
                    cooldownTimer = dashCooldown;
                }
            }
            else if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
                if (cooldownTimer <= 0f)
                    canDash = true;
            }

            if (IsGrounded)
                canDash = true;

            UpdateJumpState();
            base.Update();
        }

        void UpdateJumpState()
        {
            jump = false;
            switch (jumpState)
            {
                case JumpState.PrepareToJump:
                    jumpState = JumpState.Jumping;
                    jump = true;
                    stopJump = false;     // Important for full height
                    break;
                case JumpState.Jumping:
                    if (!IsGrounded)
                    {
                        Schedule<PlayerJumped>().player = this;
                        jumpState = JumpState.InFlight;
                    }
                    break;
                case JumpState.InFlight:
                    if (IsGrounded)
                    {
                        Schedule<PlayerLanded>().player = this;
                        jumpState = JumpState.Landed;
                    }
                    break;
                case JumpState.Landed:
                    jumpState = JumpState.Grounded;
                    break;
            }
        }

        protected override void ComputeVelocity()
        {
            // Dash boost on top of normal movement
            if (isDashing)
            {
                velocity += dashDir * dashSpeed * 30f * Time.deltaTime;
            }

            // Fixed full-height jump
            if (jump && IsGrounded)
            {
                velocity.y = jumpTakeOffSpeed * model.jumpModifier;
                jump = false;
            }

            // Removed the stopJump / early cut-off logic completely

            if (move.x > 0.01f)
                spriteRenderer.flipX = false;
            else if (move.x < -0.01f)
                spriteRenderer.flipX = true;

            animator.SetBool("grounded", IsGrounded);
            animator.SetFloat("velocityX", Mathf.Abs(velocity.x) / maxSpeed);

            targetVelocity.x = move.x * maxSpeed;

            base.ComputeVelocity();   // Restores gravity + falling
        }

        public enum JumpState
        {
            Grounded,
            PrepareToJump,
            Jumping,
            InFlight,
            Landed
        }
    }
}