using System;
using System.IO;
using System.Media;

namespace AincradDesktop
{
    internal static class AnimeVoice
    {
        private static SoundPlayer player;
        private static bool owner;

        internal static void Play(bool kirito, Stream stream)
        {
            Stop(owner);
            owner = kirito;
            player = new SoundPlayer(stream);
            try { player.Load(); player.Play(); }
            catch (InvalidOperationException) { Stop(owner); }
            catch (IOException) { Stop(owner); }
        }

        internal static void Stop(bool kirito)
        {
            if (player == null || owner != kirito) return;
            var stream = player.Stream;
            player.Stop();
            player.Dispose();
            player = null;
            if (stream != null) stream.Dispose();
        }
    }
}
