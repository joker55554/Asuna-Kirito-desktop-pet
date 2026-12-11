using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace AincradDesktop
{
    internal sealed class Companion
    {
        internal readonly PetWindow View;
        internal Pose Pose;
        internal bool FacingRight;
        internal double Since, LastTouch, NextWalk, NextBlink, WaveEnd, SpeechEnd;
        internal string LastGenerated;
        internal double DestinationX, FallSpeed, NextFloorCheck;
        internal bool Grounded;
        internal Rect Lane;

        internal Companion(PetWindow view)
        {
            View = view;
            Lane = view.WorkArea();
            Grounded = Math.Abs(view.Feet - Lane.Bottom) < 0.01;
            FacingRight = view.Kirito;
            NextBlink = view.Kirito ? 1.0 : 1.9;
            NextWalk = view.Kirito ? 8.0 : 13.0;
        }

        internal void Set(Pose pose, double now)
        {
            Pose = pose;
            Since = now;
        }

        internal void Face(double x) { FacingRight = x >= View.Center; }

        internal void Speak(string line, double now, double duration)
        {
            View.Say(line);
            SpeechEnd = now + duration;
        }

    }

    internal sealed class Companions
    {
        internal readonly Companion Kirito, Asuna;
        private readonly Random random = new Random();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        private double now, nextGreeting = 2.2, replyAt;
        private bool greetedHere;
        private Companion visitor, reply, dropped;
        private CancellationTokenSource pendingSpeech;
        private Companion pendingSpeaker, nextThinker;
        private double nextThought = 85;
        private const double RestAfter = 60;

        internal Companions(PetWindow kirito, PetWindow asuna)
        {
            Kirito = new Companion(kirito);
            Asuna = new Companion(asuna);
            kirito.Command = asuna.Command = Handle;
            foreach (var speaker in new[] { Kirito, Asuna })
                speaker.View.CustomSpeech = delegate(string text, bool japanese) {
                    Handle(speaker.View, PetCommand.Touch);
                    BeginSpeech(speaker, "", text, japanese, false);
                };
            nextThinker = Kirito;
            timer.Interval = TimeSpan.FromMilliseconds(42);
            timer.Tick += delegate { Update(clock.Elapsed.TotalSeconds); };
        }

        internal void Start() { clock.Start(); timer.Start(); }
        internal void Stop() { timer.Stop(); clock.Stop(); CancelSpeech(); AnimeVoice.Stop(true); AnimeVoice.Stop(false); }
        private Companion Other(Companion p) { return p == Kirito ? Asuna : Kirito; }

        internal void Handle(PetWindow view, PetCommand command)
        {
            var p = view == Kirito.View ? Kirito : Asuna;
            CancelSpeech();
            var other = Other(p);
            p.LastTouch = now;
            p.NextWalk = now + random.Next(7, 14);
            if (visitor != null && visitor.Pose == Pose.Walk) visitor.Set(Pose.Idle, now);
            visitor = null;
            reply = null;
            view.HideBubble();
            AnimeVoice.Stop(view.Kirito);
            p.SpeechEnd = 0;
            if (p.Pose == Pose.Walk || p.Pose == Pose.Wave) p.Set(Pose.Idle, now);
            if (command == PetCommand.Drop)
            {
                p.Lane = view.WorkArea();
                p.NextFloorCheck = now + .5;
                p.Grounded = false;
                p.FallSpeed = 0;
                p.Set(Pose.Idle, now);
                greetedHere = false;
                dropped = p;
                return;
            }
            if (!p.Grounded) return;
            switch (command)
            {
                case PetCommand.Talk:
                    p.Set(Pose.Idle, now);
                    SayNext(p);
                    break;
                case PetCommand.Visit:
                    Visit(p, other);
                    break;
                case PetCommand.Walk:
                    Wander(p);
                    break;
                case PetCommand.Wave:
                    Wave(p);
                    SayNext(p);
                    break;
                case PetCommand.Rest:
                    p.Set(p.Pose == Pose.Sit ? Pose.Idle : Pose.Sit, now);
                    break;
            }
        }

        private void SayNext(Companion p)
        {
            var other = Other(p);
            if (p.View.VoiceEnabled && other.SpeechEnd > now)
            {
                AnimeVoice.Stop(other.View.Kirito);
                other.View.HideBubble();
                other.SpeechEnd = 0;
            }
            BeginSpeech(p, p.Pose == Pose.Wave ? "目の前の友達に手を振って声をかける。" :
                "ユーザーがあなたをそっとタップした。友達として声をかけて。", null, true, false);
        }

        private void CancelSpeech()
        {
            if (pendingSpeech == null) return;
            pendingSpeech.Cancel();
            pendingSpeech = null;
            pendingSpeaker.SpeechEnd = 0;
            pendingSpeaker.View.HideBubble();
            pendingSpeaker = null;
        }

        private void BeginSpeech(Companion speaker, string scene, string literal, bool japanese, bool inviteReply)
        {
            CancelSpeech();
            bool kirito = speaker.View.Kirito;
            AnimeVoice.Stop(kirito);
            pendingSpeaker = speaker;
            var request = pendingSpeech = new CancellationTokenSource();
            var token = request.Token;
            nextThought = now + random.Next(90, 165);
            bool audible = speaker.View.VoiceEnabled;
            string previous = speaker.LastGenerated;
            string context = scene + (kirito ? " アスナ" : " キリト君") +
                (Near() ? "がそばにいる。" : "は少し離れた場所にいる。");
            speaker.View.Say("…");
            speaker.SpeechEnd = double.PositiveInfinity;
            Task.Run(() => CharacterSpeech.Make(kirito, context, literal, japanese, previous, audible, token))
                .ContinueWith(task => {
                    var error = task.Exception;
                    speaker.View.Dispatcher.BeginInvoke(new Action(delegate {
                        request.Dispose();
                        if (pendingSpeech != request) return;
                        pendingSpeech = null;
                        pendingSpeaker = null;
                        if (error != null || task.IsCanceled)
                        {
                            speaker.Speak("もう一度タップしてくれる？", now, 3);
                            Trace.WriteLine(error);
                            return;
                        }
                        var line = task.Result;
                        if (literal == null) speaker.LastGenerated = line.Text;
                        if (speaker.View.VoiceEnabled && line.Audio != null)
                            AnimeVoice.Play(kirito, new MemoryStream(line.Audio, false));
                        speaker.Speak(line.Text, now, line.Seconds + .55);
                        if (inviteReply)
                        {
                            reply = Other(speaker);
                            replyAt = speaker.SpeechEnd + .15;
                        }
                    }));
                });
        }

        private void WalkTo(Companion p, double x, Rect area)
        {
            var v = p.View;
            x = Math.Max(area.Left + v.Width / 2, Math.Min(area.Right - v.Width / 2, x));
            p.DestinationX = x;
            if (Math.Abs(x - v.Center) > 1) p.Face(x);
            p.Set(Pose.Walk, now);
        }

        private void Wander(Companion p)
        {
            var v = p.View;
            var area = p.Lane;
            double distance = v.Height * (0.45 + random.NextDouble() * 0.70);
            int dir = random.Next(2) == 0 ? -1 : 1;
            double space = dir > 0 ? area.Right - v.Left - v.Width : v.Left - area.Left;
            if (space < distance * 0.65) dir = -dir;
            WalkTo(p, v.Center + dir * distance, area);
        }

        private void Visit(Companion p, Companion friend)
        {
            var v = p.View;
            var target = friend.View;
            Rect area = p.Lane;
            if (area != friend.Lane)
            {
                p.Speak("同じ画面に連れてきてくれる？", now, 3);
                return;
            }
            if (!friend.Grounded || friend.View.Busy) return;
            if (Near()) { Greet(p); return; }
            friend.Set(Pose.Idle, now);
            friend.LastTouch = now;
            friend.View.HideBubble();
            AnimeVoice.Stop(target.Kirito);
            friend.SpeechEnd = 0;
            friend.Face(v.Center);
            double gap = (v.Height + target.Height) * 0.245;
            int side = v.Center <= target.Center ? -1 : 1;
            double x = target.Center + side * gap;
            if (x < area.Left + v.Width / 2 || x > area.Right - v.Width / 2)
                x = target.Center - side * gap;
            visitor = p;
            WalkTo(p, x, area);
        }

        private bool Near()
        {
            var k = Kirito.View;
            var a = Asuna.View;
            double height = (k.Height + a.Height) / 2;
            return Kirito.Grounded && Asuna.Grounded && Kirito.Lane == Asuna.Lane &&
                !k.Held && !a.Held &&
                Math.Abs(k.Center - a.Center) <= height * 0.64;
        }

        private void Wave(Companion p)
        {
            p.Set(Pose.Wave, now);
            p.WaveEnd = now + 1.7;
        }

        private void Greet(Companion p)
        {
            var friend = Other(p);
            visitor = null;
            greetedHere = true;
            nextGreeting = now + 12;
            double gap = (p.View.Height + friend.View.Height) * 0.21;
            double apart = p.View.Center - friend.View.Center;
            if (Math.Abs(apart) < gap * 0.7)
            {
                Rect area = p.Lane;
                int side = apart == 0 ? (p.View.Kirito ? -1 : 1) : Math.Sign(apart);
                double x = friend.View.Center + side * gap;
                if (x - p.View.Width / 2 < area.Left || x + p.View.Width / 2 > area.Right)
                    x = friend.View.Center - side * gap;
                p.View.Place(p.View.Height, x, p.View.Feet, area);
            }
            p.Face(friend.View.Center);
            friend.Face(p.View.Center);
            Wave(p);
            friend.Set(Pose.Idle, now);
            friend.SpeechEnd = 0;
            friend.View.HideBubble();
            AnimeVoice.Stop(friend.View.Kirito);
            p.NextWalk = friend.NextWalk = now + 7;
            BeginSpeech(p, "相棒と落ち合った。一緒に散歩しないか、気軽に誘って。", null, true, true);
        }

        private void AdvanceFloor(Companion p, double dt)
        {
            var v = p.View;
            if (v.Held) { p.FallSpeed = 0; return; }
            if (now >= p.NextFloorCheck)
            {
                Rect area = v.WorkArea();
                if (area != p.Lane)
                {
                    p.Lane = area;
                    if (p.Pose == Pose.Walk) p.Set(Pose.Idle, now);
                    visitor = null;
                    v.Place(v.Height, v.Center, v.Feet, area);
                }
                p.NextFloorCheck = now + .5;
            }
            double remaining = p.Lane.Bottom - v.Feet;
            if (remaining > .01)
            {
                if (p.Grounded) p.Set(Pose.Idle, now);
                double speed = Math.Min(1450, p.FallSpeed + 1900 * dt);
                double step = (p.FallSpeed + speed) * .5 * dt;
                p.FallSpeed = speed;
                v.Place(v.Height, v.Center, v.Feet + Math.Min(step, remaining), p.Lane);
            }
            else if (remaining < -.01) v.Place(v.Height, v.Center, p.Lane.Bottom, p.Lane);
            p.Grounded = Math.Abs(v.Feet - p.Lane.Bottom) <= .01;
            if (p.Grounded) p.FallSpeed = 0;
        }

        private void Advance(Companion p, double dt)
        {
            var v = p.View;
            if (p.SpeechEnd > 0 && now >= p.SpeechEnd)
            {
                p.SpeechEnd = 0;
                v.HideBubble();
            }
            if (v.Busy || !p.Grounded) return;
            if (p.Pose == Pose.Wave && now >= p.WaveEnd) p.Set(Pose.Idle, now);
            bool inVisit = visitor != null;
            if (!inVisit && reply == null && now >= p.SpeechEnd && now - p.LastTouch >= RestAfter)
            {
                if (p.Pose != Pose.Sit) p.Set(Pose.Sit, now);
            }
            if (p.Pose == Pose.Walk)
            {
                double remaining = p.DestinationX - v.Center;
                double stride = dt * v.Height * (p == visitor ? 0.33 : 0.22);
                if (Math.Abs(remaining) <= Math.Max(0.1, stride))
                {
                    v.Place(v.Height, p.DestinationX, p.Lane.Bottom, p.Lane);
                    p.Set(Pose.Idle, now);
                    p.NextWalk = now + random.Next(6, 14);
                    if (p == visitor) { if (Near()) Greet(p); else visitor = null; }
                }
                else
                {
                    v.Place(v.Height, v.Center + Math.Sign(remaining) * stride, p.Lane.Bottom, p.Lane);
                }
            }
            else if (p.Pose == Pose.Idle && !inVisit && reply == null && v.Roaming &&
                now >= p.NextWalk && now >= p.SpeechEnd)
            {
                Wander(p);
            }
        }

        private void Draw(Companion p)
        {
            double blinkAge = now - p.NextBlink;
            int frame = 0;
            if (blinkAge >= 0 && blinkAge < 0.19) frame = blinkAge < 0.05 || blinkAge > 0.13 ? 1 : 2;
            else if (blinkAge >= 0.19) p.NextBlink = now + 2.8 + random.NextDouble() * 3.3;
            p.View.Render(p.Pose, p.FacingRight, Math.Max(0, now - p.Since), frame, now);
        }

        internal void Update(double seconds)
        {
            double dt = Math.Max(0, Math.Min(0.12, seconds - now));
            now = seconds;
            AdvanceFloor(Kirito, dt);
            AdvanceFloor(Asuna, dt);
            Advance(Kirito, dt);
            Advance(Asuna, dt);
            bool near = Near();
            if (!near) greetedHere = false;
            if (reply != null && now >= replyAt)
            {
                if (near && !reply.View.Busy)
                {
                    Wave(reply);
                    BeginSpeech(reply, "相棒が「" + Other(reply).LastGenerated +
                        "」と言った。その言葉に短く返事をして。", null, true, false);
                }
                reply = null;
            }
            if (near && !greetedHere && (now >= nextGreeting || dropped != null) && !Kirito.View.Busy && !Asuna.View.Busy &&
                Kirito.Pose != Pose.Sit && Asuna.Pose != Pose.Sit &&
                Kirito.SpeechEnd <= now && Asuna.SpeechEnd <= now)
                Greet(dropped ?? visitor ?? (Asuna.Pose == Pose.Walk ? Asuna : Kirito));
            if (dropped != null && dropped.Grounded && !dropped.View.Held) dropped = null;
            if (now >= nextThought && pendingSpeech == null && reply == null && visitor == null &&
                nextThinker.Grounded && !Asuna.View.Busy && !Kirito.View.Busy && Asuna.SpeechEnd <= now && Kirito.SpeechEnd <= now)
            {
                BeginSpeech(nextThinker, nextThinker.Pose == Pose.Sit ? "タスクバーに腰かけて、一息ついている。今思ったことをつぶやいて。" :
                    "デスクトップのタスクバーに立っている。今の時刻に合うひと言を友達にかけて。", null, true, false);
                nextThinker = Other(nextThinker);
            }
            Draw(Kirito);
            Draw(Asuna);
        }
    }
}
