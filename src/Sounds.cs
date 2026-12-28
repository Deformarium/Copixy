using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Copixy
{
    /// <summary>
    /// The two sounds: the countdown tick and the shutter (resources\sounds\*.wav, embedded as "sound.*").
    /// Played by winmm from pinned memory: SoundPlayer hands a movable array to an asynchronous call.
    /// </summary>
    static class Sounds
    {
        [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
        static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);
        const uint Async = 0x1, NoDefault = 0x2, Memory = 0x4;

        static IntPtr tick, capture;

        /// <summary>One second of the countdown.</summary>
        public static void Tick() { Play("tick.wav", ref tick); }

        /// <summary>The screenshot is taken.</summary>
        public static void Capture() { Play("capture.wav", ref capture); }

        /// <summary>Returns at once; a missing sound device is not an error. A new sound cuts off the previous one.</summary>
        static void Play(string name, ref IntPtr data)
        {
            try
            {
                if (data == IntPtr.Zero) data = Load(name);
                if (data != IntPtr.Zero) PlaySound(data, IntPtr.Zero, Async | NoDefault | Memory);
            }
            catch { }
        }

        /// <summary>The wav file in memory that stays where it is until the program exits.</summary>
        static IntPtr Load(string name)
        {
            using (var s = Res.Open("sound." + name))
            {
                if (s == null) return IntPtr.Zero;
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    return GCHandle.Alloc(m.ToArray(), GCHandleType.Pinned).AddrOfPinnedObject();
                }
            }
        }
    }
}
