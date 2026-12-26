// Wiring: which factory calls this build contains. The shipped app defines none of the switches below, so the unproven
// calls are not merely disabled: they are not in the EXE (IL test, tools/tests/test_media_app.py). Each switch adds files
// from src/MediaApp/pending/ and exists for the rehearsal against the fake SDK (src/MediaApp/rehearsal/) until its calls are
// proven on the unit (docs/01 rule 9, docs/61):
//   VP2_ART        album covers (ArtReader.cs; docs/59 §9)
//   VP2_RADIO_COMMANDS   seek/presets (docs/57 R2). Besides the switch they need their kinds in CommandKinds below
//   VP2_RADIO      the AM/FM tuner reads (RadioReader.cs; docs/60). Without it: "the radio is playing", as before
// No windows and no threads here: MediaApp.cs and the rehearsal drive it the same way.
using System;
using Media.Core;

namespace Vp2Media
{
    public sealed class Wiring
    {
        /// <summary>The master switch for every command, and the kinds that have the owner's go and have run on the unit (docs/59 §10).</summary>
        public const bool ControlsEnabled = true;
        public const int CommandKinds = CommandKind.PlayPause | CommandKind.Skip | CommandKind.Source;
        /// <summary>Hard keys are only logged until it is known whether the factory acts on the same press (docs/61 A2b): a skip would count twice.</summary>
        public static readonly bool KeysEnabled = false;

        private readonly LogLine log;
        private readonly IImageDecoder decoder;
        private readonly ArtStore covers = new ArtStore();
        private readonly FactoryReader reader = new FactoryReader();   // one per process: the native SDK keeps one player per type
        private readonly MediaEvents events = new MediaEvents();
        private readonly EventClient client;
        private readonly MetadataReader metadata;
#if VP2_ART
        private readonly ArtReader art;
#endif
        private readonly MediaCommands mediaCommands = new MediaCommands();
#if VP2_RADIO_COMMANDS
        private readonly RadioCommands radioCommands = new RadioCommands();
#endif
#if VP2_RADIO
        private readonly RadioReader radio = new RadioReader();
#endif

        /// <summary>window: receives the SDK's messages; IntPtr.Zero: none yet (Attach), and without messages the engine asks for no titles.</summary>
        public Wiring(IntPtr window, LogLine log, IImageDecoder decoder)
        {
            this.log = log;
            this.decoder = decoder;
#if VP2_ART
            art = new ArtReader(log);
            reader.Hooks.Add(art);
#endif
            reader.Hooks.Add(mediaCommands);
            client = new EventClient(window, log);
            metadata = new MetadataReader(log);
            reader.Hooks.Add(client);
            reader.Hooks.Add(metadata);
            events.Enabled = window != IntPtr.Zero;
        }

        /// <summary>GUI thread: from now on messages can come, so titles can be asked for.</summary>
        public void Attach(IntPtr window) { client.Attach(window); events.Enabled = window != IntPtr.Zero; }

        private string commandError = "";
        public string CommandError { get { return commandError; } }

        /// <summary>Worker thread. False when this build cannot send it, the unit refused it or the call failed.</summary>
        public bool Send(Command c)
        {
            commandError = "(not in this build)";
            try
            {
                if (c.Source != MediaSource.Radio || c.What == AppCommand.Bluetooth) { commandError = ""; return mediaCommands.Send(c); }
#if VP2_RADIO_COMMANDS
                if (c.Source == MediaSource.Radio) { commandError = ""; return radioCommands.Send(c); }
#endif
            }
            catch (Exception ex) { commandError = ex.GetType().Name + ": " + ex.Message; }
            return false;
        }

        public ArtStore Covers { get { return covers; } }
        public MediaEvents Events { get { return events; } }
        public FactoryReader Reader { get { return reader; } }

        /// <summary>The worker starts (worker thread): a fresh engine, so nothing of the last session is shown again but the song it may recall.</summary>
        public MediaEngine Open(LastSong last)
        {
            events.Take();
            client.Open();
            metadata.Reset();
            MediaEngine e = new MediaEngine(reader, metadata, Radio(), events, log, last);
#if VP2_ART
            e.UseArt(art, decoder, covers);
#endif
            return e;
        }

        private IRadioFeed Radio()
        {
#if VP2_RADIO
            return radio;
#else
            return null;
#endif
        }

        /// <summary>Registers for messages whatever is known and not registered yet (worker thread, after a poll).</summary>
        public void Register() { client.Register(); }

        /// <summary>The worker ends (worker thread).</summary>
        public void Close()
        {
            client.Close();
        }
    }
}
