// Bellwrought.Input — the one haptics owner (A6 §4.5: "all requests go through one HapticsService that stacks by max").
// Presentation only: it reacts to combat events and never touches combat truth. Durations are real seconds (a pad motor
// runs in wall time; hit-stop must not stretch a 60 ms pulse), advanced by the host once per rendered frame.
using System;
using UnityEngine.InputSystem;

namespace Bellwrought.Input
{
    public readonly struct RumbleProfile
    {
        public readonly float Low;
        public readonly float High;
        public readonly float Seconds;

        public RumbleProfile(float low, float high, float seconds)
        {
            Low = low; High = high; Seconds = seconds;
        }

        public static readonly RumbleProfile None = new RumbleProfile(0f, 0f, 0f);
        public bool IsSilent => Seconds <= 0f || (Low <= 0f && High <= 0f);
    }

    public enum RumbleEvent : byte { LightHit, HeavyHit, PerfectGuard, GuardHit, Break, DamageTaken, GuardBreak }

    /// <summary>A6 §4.5 table (initial values; low/high motor speed, milliseconds).</summary>
    public static class RumbleTable
    {
        public static RumbleProfile Get(WeaponId weapon, RumbleEvent evt)
        {
            switch (evt)
            {
                case RumbleEvent.LightHit:
                    switch (weapon)
                    {
                        case WeaponId.GraveMaul: return Ms(0.35f, 0.20f, 90);
                        case WeaponId.ThornGlaive: return Ms(0.12f, 0.30f, 50);
                        default: return Ms(0.10f, 0.35f, 60);
                    }
                case RumbleEvent.HeavyHit:
                    switch (weapon)
                    {
                        case WeaponId.GraveMaul: return Ms(0.70f, 0.30f, 160);
                        case WeaponId.ThornGlaive: return Ms(0.35f, 0.40f, 100);
                        default: return Ms(0.30f, 0.45f, 110);
                    }
                case RumbleEvent.PerfectGuard:
                    switch (weapon)
                    {
                        case WeaponId.GraveMaul: return Ms(0.10f, 0.60f, 60);
                        case WeaponId.ThornGlaive: return Ms(0.00f, 0.55f, 45);
                        default: return Ms(0.00f, 0.60f, 45);
                    }
                case RumbleEvent.GuardHit: return Ms(0.25f, 0.15f, 70);
                case RumbleEvent.Break:
                    switch (weapon)
                    {
                        case WeaponId.GraveMaul: return Ms(0.80f, 0.50f, 260);
                        case WeaponId.ThornGlaive: return Ms(0.55f, 0.60f, 200);
                        default: return Ms(0.60f, 0.60f, 220);
                    }
                case RumbleEvent.DamageTaken: return Ms(0.45f, 0.25f, 120);
                case RumbleEvent.GuardBreak: return Ms(0.70f, 0.10f, 300);
                default: return RumbleProfile.None;
            }
        }

        private static RumbleProfile Ms(float low, float high, int milliseconds) => new RumbleProfile(low, high, milliseconds / 1000f);
    }

    /// <summary>Motor sink; the pad implementation talks to Gamepad.current, tests record calls.</summary>
    public interface IRumbleOutput
    {
        void SetMotorSpeeds(float low, float high);
        void Stop();
    }

    public sealed class GamepadRumbleOutput : IRumbleOutput
    {
        public void SetMotorSpeeds(float low, float high)
        {
            Gamepad pad = Gamepad.current;
            if (pad != null) pad.SetMotorSpeeds(low, high);
        }

        public void Stop()
        {
            Gamepad pad = Gamepad.current;
            if (pad != null) pad.SetMotorSpeeds(0f, 0f);
        }
    }

    public sealed class RumbleService
    {
        private readonly IRumbleOutput _output;
        private float _low, _high;
        private double _remaining;
        private float _appliedLow = -1f, _appliedHigh = -1f;
        private bool _enabled = true;
        private float _intensity = 1f;
        private bool _paused;

        public RumbleService(IRumbleOutput output)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
        }

        /// <summary>Accessibility off switch (spec §23.8 "vibration"). Turning it off stops the motors immediately.</summary>
        public bool Enabled
        {
            get { return _enabled; }
            set { _enabled = value; if (!value) Stop(); }
        }

        /// <summary>Vibration 0–1 (scales every request).</summary>
        public float Intensity
        {
            get { return _intensity; }
            set { _intensity = value < 0f ? 0f : (value > 1f ? 1f : value); }
        }

        public float CurrentLow => _low;
        public float CurrentHigh => _high;
        public double SecondsRemaining => _remaining;
        public bool IsActive => _remaining > 0.0 && (_low > 0f || _high > 0f);
        public int Requests { get; private set; }

        /// <summary>Stack by max on each motor and on the remaining time (never by sum).</summary>
        public void Request(in RumbleProfile profile)
        {
            Requests++;
            if (!_enabled || _paused || profile.IsSilent || _intensity <= 0f) return;
            float low = profile.Low * _intensity;
            float high = profile.High * _intensity;
            if (low > _low) _low = low;
            if (high > _high) _high = high;
            if (profile.Seconds > _remaining) _remaining = profile.Seconds;
            Apply();
        }

        public void Request(WeaponId weapon, RumbleEvent evt)
        {
            RumbleProfile p = RumbleTable.Get(weapon, evt);
            Request(in p);
        }

        /// <summary>Host calls once per rendered frame with the real (unscaled) delta.</summary>
        public void Advance(double realDelta)
        {
            if (_remaining <= 0.0) return;
            if (realDelta > 0.0) _remaining -= realDelta;
            if (_remaining <= 0.0) Stop();
        }

        /// <summary>Pause/focus loss: motors off, requests ignored until Resume (A6 §4.5 InputSystem.PauseHaptics).</summary>
        public void Pause()
        {
            _paused = true;
            Stop();
        }

        public void Resume()
        {
            _paused = false;
        }

        /// <summary>Scene change / death: everything off and cleared.</summary>
        public void Stop()
        {
            _low = 0f; _high = 0f; _remaining = 0.0;
            if (_appliedLow != 0f || _appliedHigh != 0f)
            {
                _output.Stop();
                _appliedLow = 0f; _appliedHigh = 0f;
            }
        }

        private void Apply()
        {
            if (_low == _appliedLow && _high == _appliedHigh) return;
            _appliedLow = _low; _appliedHigh = _high;
            _output.SetMotorSpeeds(_low, _high);
        }
    }
}
