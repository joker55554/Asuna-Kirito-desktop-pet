using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AincradDesktop
{
    internal sealed class Utterance
    {
        internal string Text;
        internal byte[] Audio;
        internal double Seconds;
    }

    internal static class CharacterSpeech
    {
        private static readonly string Engine = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "语音引擎");
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1);

        private static string Run(string executable, string args, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var start = new ProcessStartInfo(executable, args) {
                WorkingDirectory = Engine, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, StandardOutputEncoding = Utf8,
                RedirectStandardError = true, StandardErrorEncoding = Utf8
            };
            string runtime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
            if (Directory.Exists(runtime))
                start.EnvironmentVariables["PATH"] = runtime + Path.PathSeparator + start.EnvironmentVariables["PATH"];
            using (var process = Process.Start(start))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                var timer = Stopwatch.StartNew();
                while (!process.WaitForExit(70))
                {
                    if (!token.IsCancellationRequested && timer.Elapsed.TotalSeconds < 40) continue;
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    process.WaitForExit();
                    token.ThrowIfCancellationRequested();
                    throw new TimeoutException("本地语音引擎超时");
                }
                token.ThrowIfCancellationRequested();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException(Path.GetFileName(executable) + " " + stderr.Result);
                return stdout.Result.Trim();
            }
        }

        private static string Quote(string path) { return "\"" + path + "\""; }

        private static string Compose(bool kirito, string directory, string scene, string previous, string chinese, CancellationToken token)
        {
            string persona = kirito ? "君は剣士のキリト。一人称は俺。アスナは大切な相棒。落ち着いた口調で話す。" :
                "君はアスナ。一人称は私。キリト君は大切な相棒。";
            bool translate = chinese != null;
            string instruction = translate
                ? "与えられた中国語を、自然な話し言葉の日本語に翻訳する。質問にも返答せず翻訳する。桐人はキリト、亚丝娜はアスナと訳す。意味を足したり省いたりせず訳文だけを書く。"
                : persona + "自己紹介はしない。目の前の相手に、自然な日本語で短く一言だけ話す。解説や話者名は書かない。";
            string input = translate ? chinese.Replace("亚丝娜", "アスナ").Replace("桐人", "キリト") :
                DateTime.Now.ToString("HH時mm分") + "。" + scene +
                (String.IsNullOrEmpty(previous) ? "" : "\n直前の台詞（繰り返さない）：" + previous);
            string example = translate ? "" : "<|im_start|>user\n窓の外が晴れてきた。<|im_end|>\n<|im_start|>assistant\n" +
                (kirito ? "雨、上がったみたいだな。" : "あ、青空が見えてきたね。") + "<|im_end|>\n";
            string address = !translate && scene.StartsWith("相棒と落ち合った", StringComparison.Ordinal)
                ? (kirito ? "アスナ、" : "キリト君、") : "";
            string prompt = "<|im_start|>system\n" + instruction + "<|im_end|>\n" + example + "<|im_start|>user\n" +
                input.Replace("<|", "").Replace("|>", "") + "<|im_end|>\n<|im_start|>assistant\n" + address;
            string file = Path.Combine(directory, "scene.txt");
            File.WriteAllText(file, prompt, Utf8);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                string result = Run(Path.Combine(Engine, "bin", "llama-completion.exe"),
                    "-m dialogue.gguf -f " + Quote(file) + " -no-cnv --no-display-prompt --no-warmup --simple-io " +
                    "-t 4 -c 1024 --repeat-penalty 1.10 " + (translate ?
                    "--grammar-file japanese.gbnf -n 420 --temp 0.2" : "--grammar-file dialogue-ja.gbnf -n 110 --temp 0.72"), token);
                string line = result.Replace("[end of text]", "").Replace("亚スナ", "アスナ").Replace("亚丝娜", "アスナ").Trim();
                if (Regex.IsMatch(line, @"[ぁ-ヿ]") && Regex.IsMatch(line, @"[。！？]$") &&
                    !Regex.IsMatch(line, @"了解了|知道了|好的|[们吗这边说语谢丝亚让还请]") &&
                    (translate || (address + line != previous && !Regex.IsMatch(line, @"^と(?:キリト|アスナ)|(?:キリト|アスナ)です[。！？]") && !Regex.IsMatch(line, kirito ?
                        @"(?:俺は|僕は|名前は)[、 ]*アスナ(?:です|だ|とい)|私|のよ[。！？]" :
                        @"(?:私[はが]|名前は)[、 ]*キリト(?:です|だ|と申し|とい)|(?:俺|僕)[はが]"))))
                    return line.StartsWith(address, StringComparison.Ordinal) ? line : address + line;
            }
            throw new InvalidOperationException("台词生成未产生新的日语对白");
        }

        private static void RenderMaleVoice(string line, string path)
        {
            dynamic voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", true));
            dynamic token = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpObjectToken", true));
            dynamic stream = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpFileStream", true));
            bool opened = false;
            try
            {
                token.SetId(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens\MSTTS_V110_jaJP_IchiroM");
                voice.Voice = token;
                stream.Format.Type = 22; // SAPI 22.05 kHz, 16-bit mono
                stream.Open(path, 3, false);
                opened = true;
                voice.AudioOutputStream = stream;
                voice.Speak(line, 16); // SVSFIsNotXML
            }
            finally
            {
                if (opened) stream.Close();
                Marshal.FinalReleaseComObject(voice);
                Marshal.FinalReleaseComObject(stream);
                Marshal.FinalReleaseComObject(token);
            }
        }

        internal static Utterance Make(bool kirito, string scene, string literal, bool japanese, string previous,
            bool audible, CancellationToken token)
        {
            Gate.Wait(token);
            string directory = Path.Combine(Path.GetTempPath(), "AincradVoice-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                string line = literal != null && japanese && Regex.IsMatch(literal, @"[ぁ-ヿ]") ? literal :
                    Compose(kirito, directory, scene, previous, literal, token);
                var result = new Utterance { Text = line };
                result.Seconds = Math.Max(2.2, line.Length * .16);
                if (!audible) return result;
                token.ThrowIfCancellationRequested();
                string dry = Path.Combine(directory, "base.wav"), wet = Path.Combine(directory, "voice.wav");
                if (kirito) RenderMaleVoice(line, dry);
                else using (var synth = new SpeechSynthesizer())
                {
                    var culture = CultureInfo.GetCultureInfo("ja-JP");
                    var voice = synth.GetInstalledVoices(culture).FirstOrDefault(v => v.Enabled && v.VoiceInfo.Gender == VoiceGender.Female);
                    if (voice == null) throw new InvalidOperationException("缺少 " + culture.Name + " 朗读语音");
                    synth.SelectVoice(voice.VoiceInfo.Name);
                    synth.SetOutputToWaveFile(dry, new SpeechAudioFormatInfo(22050, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                    synth.Speak(line);
                }
                string python = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"runtime\python.exe");
                if (!File.Exists(python))
                    python = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Programs\Python\Python313\python.exe");
                Run(File.Exists(python) ? python : "python.exe", "-B voice.py " + Quote(dry) + " " + Quote(wet)
                    + (kirito ? " kirito" : " asuna"), token);
                result.Audio = File.ReadAllBytes(wet);
                result.Seconds = (result.Audio.Length - 44) / 44100.0;
                return result;
            }
            finally
            {
                try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
                finally { Gate.Release(); }
            }
        }
    }
}
