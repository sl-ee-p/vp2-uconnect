// Wiring: which factory calls this build contains. The shipped app defines none of the switches below, so the unproven
// calls are not merely disabled: they are not in the EXE (IL test, tools/tests/test_media_app.py). Each switch adds files
// from src/MediaApp/pending/ and exists for the rehearsal against the fake SDK (src/MediaApp/rehearsal/) until its calls are
// proven on the unit (docs/01 rule 9, docs/61):
//   VP2_EVENTS     client registration, playlist browsing (EventClient.cs, MetadataReader.cs; docs/57 R1b/R1c)
//   VP2_ART        album covers (ArtReader.cs; docs/59 §9). Needs VP2_EVENTS to ever read one
//   VP2_MEDIA_COMMANDS, VP2_RADIO_COMMANDS
//                  play/pause/skip and seek/presets (docs/57 R2). Besides the switch they need ControlsEnabled below
//   VP2_RADIO      the AM/FM tuner reads (RadioReader.cs; docs/60). Without it: "the radio is playing", as before
// No windows and no threads here: MediaApp.cs and the rehearsal drive it the same way.
using System;
using Media.Core;

namespace Vp2Media
{
    public sealed class Wiring
    {
        /// <summary>The master switch for every command (docs/59 §10). Only the owner's go on the car (R2) changes it.</summary>
        public const bool ControlsEnabled = false;

        private readonly LogLine log;
        private readonly IImageDecoder decoder;
        private readonly ArtStore covers = new ArtStore();
        private readonly FactoryReader reader = new FactoryReader();   // one per process: the native SDK keeps one player per type
        private readonly MediaEvents events = new MediaEvents();
#if VP2_EVENTS
        private readonly EventClient client;
        private readonly MetadataReader metadata;
#endif
#if VP2_ART
        private readonly ArtReader art;
#endif
#if VP2_MEDIA_COMMANDS
        private readonly MediaCommands mediaCommands = new MediaCommands();
#endif
#if VP2_RADIO_COMMANDS
        private readonly RadioCommands radioCommands = new RadioCommands();
#endif
#if VP2_RADIO
        private readonly RadioReader radio = new RadioReader();
#endif

        /// <summary>window: receives the SDK's messages when VP2_EVENTS is compiled in; unused otherwise.</summary>
        public Wiring(IntPtr window, LogLine log, IImageDecoder decoder)
        {
            this.log = log;
            this.decoder = decoder;
#if VP2_ART
            art = new ArtReader(log);
            reader.Hooks.Add(art);
#endif
#if VP2_MEDIA_COMMANDS
            reader.Hooks.Add(mediaCommands);
#endif
#if VP2_EVENTS
            client = new EventClient(window, log);
            metadata = new MetadataReader(log);
            reader.Hooks.Add(client);
            reader.Hooks.Add(metadata);
            events.Enabled = true;
#endif
        }

        private string commandError = "";
        public string CommandError { get { return commandError; } }

        /// <summary>Worker thread. False when this build cannot send it, the unit refused it or the call failed.</summary>
        public bool Send(Command c)
        {
            commandError = "(not in this build)";
            try
            {
#if VP2_MEDIA_COMMANDS
                if (c.Source != MediaSource.Radio) { commandError = ""; return mediaCommands.Send(c); }
#endif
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

        /// <summary>The worker starts (worker thread): a fresh engine, so nothing of the last session is shown again.</summary>
        public MediaEngine Open()
        {
            events.Take();
#if VP2_EVENTS
            client.Open();
            metadata.Reset();
#endif
            MediaEngine e = new MediaEngine(reader, Metadata(), Radio(), events, log);
#if VP2_ART
            e.UseArt(art, decoder, covers);
#endif
            return e;
        }

        private IMetadataFeed Metadata()
        {
#if VP2_EVENTS
            return metadata;
#else
            return null;
#endif
        }

        private IRadioFeed Radio()
        {
#if VP2_RADIO
            return radio;
#else
            return null;
#endif
        }

        /// <summary>The worker ends (worker thread).</summary>
        public void Close()
        {
#if VP2_EVENTS
            client.Close();
#endif
        }
    }
}
