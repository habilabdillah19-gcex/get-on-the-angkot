using System;
using Godot;

namespace Angkot3D
{
    /// <summary>Three loops of the same engine, mixed by the pedal and tuned by its speed. In the cabin the walls take the high tones away.</summary>
    public sealed partial class EngineSound : Node
    {
        const string Bus = "Mesin";
        readonly AudioStreamPlayer idle, coast, pull;
        readonly AudioEffectLowPassFilter walls = new AudioEffectLowPassFilter { CutoffHz = 1500f, Resonance = 0.4f };

        public EngineSound()
        {
            Name = "Engine sound";
            int bus = AudioServer.GetBusIndex(Bus);
            if (bus < 0)
            {
                bus = AudioServer.BusCount;
                AudioServer.AddBus();
                AudioServer.SetBusName(bus, Bus);
                AudioServer.AddBusEffect(bus, walls);
            }
            AddChild(idle = Loop("Engine_Idle"));
            AddChild(coast = Loop("Engine_Coast"));
            AddChild(pull = Loop("Engine_Pull"));
        }

        static AudioStreamPlayer Loop(string file)
        {
            var sound = GD.Load<AudioStreamWav>("res://art/sounds/" + file + ".wav");
            sound.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            sound.LoopBegin = 0;
            sound.LoopEnd = Mathf.RoundToInt((float)sound.GetLength() * sound.MixRate);
            return new AudioStreamPlayer { Stream = sound, Bus = Bus, VolumeDb = -80f };
        }

        static void Play(AudioStreamPlayer p, float volume, float pitch)
        {
            bool heard = volume > 0.004f;
            if (heard != p.Playing)
            {
                if (heard) p.Play();
                else p.Stop();
            }
            if (!heard) return;
            p.VolumeDb = Mathf.LinearToDb(volume);
            p.PitchScale = Mathf.Clamp(pitch, 0.3f, 2.5f);
        }

        /// <param name="loud">0 on pages and when the player wants silence.</param>
        public void Refresh(EngineNote note, float loud, bool inside, float dt)
        {
            walls.CutoffHz = Mathf.Lerp(walls.CutoffHz, inside ? 1500f : 7000f, Space.Ease(6f, dt));
            float up = Mathf.Clamp((note.Rpm - 1000f) / 900f, 0f, 1f), alive = Mathf.Clamp(note.Rpm / 600f, 0f, 1f) * loud;
            Play(idle, alive * (1f - up) * 0.42f, note.Rpm / 850f);
            Play(coast, alive * up * (1f - 0.75f * note.Load) * 0.36f, note.Rpm / 2000f);
            Play(pull, alive * Mathf.Max(up, note.Load * 0.6f) * note.Load * 0.62f, note.Rpm / 2400f);
        }
    }
}
