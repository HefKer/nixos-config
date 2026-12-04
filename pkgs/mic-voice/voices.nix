# The mic voices, one entry each: a name and its effect chain, run in order on the denoised, boosted voice (values from the HefKer/nixos-issues#183 prototype).
{
  builtin,
  ladspa,
  swh,
  tap,
  rubberband,
}:
[
  {
    # A bad webcam mic: 300 Hz-3 kHz band, a small room's echo, heavy compression, slight clipping, a little room noise.
    name = "webcam";
    chain = [
      (builtin "bq_highpass" {
        Freq = 300.0;
        Q = 0.707;
      })
      (builtin "bq_highpass" {
        Freq = 300.0;
        Q = 0.707;
      })
      (builtin "bq_lowpass" {
        Freq = 3000.0;
        Q = 0.707;
      })
      (builtin "bq_lowpass" {
        Freq = 3000.0;
        Q = 0.707;
      })
      (
        ladspa "${swh}/plate_1423.so" "plate" {
          "Reverb time" = 0.4;
          "Damping" = 0.7;
          "Dry/wet mix" = 0.18;
        }
        // {
          outPort = "Left output";
        }
      )
      (ladspa "${swh}/sc4m_1916.so" "sc4m" {
        "Attack time (ms)" = 2.0;
        "Release time (ms)" = 80.0;
        "Threshold level (dB)" = -28.0;
        "Ratio (1:n)" = 10.0;
        "Makeup gain (dB)" = 16.0;
      })
      (ladspa "${tap}/tap_sigmoid.so" "tap_sigmoid" {
        "Pre Gain [dB]" = 6.0;
        "Post Gain [dB]" = -4.0;
      })
      (ladspa "${tap}/tap_pinknoise.so" "tap_pinknoise" { "Noise Level [dB]" = -48.0; })
    ];
  }
  {
    # Bass cut and presence boosted, driven ~30x into overdrive, hard-clipped, crushed to 4 bits; peaks near -9 dBFS so an app's limiter leaves it alone.
    name = "blown-out";
    chain = [
      (builtin "bq_lowshelf" {
        Freq = 300.0;
        Q = 0.707;
        Gain = -8.0;
      })
      (builtin "bq_highshelf" {
        Freq = 2500.0;
        Q = 0.707;
        Gain = 9.0;
      })
      (builtin "linear" { Mult = 30.0; })
      (ladspa "${swh}/foverdrive_1196.so" "foverdrive" { "Drive level" = 3.0; })
      (builtin "clamp" {
        Min = -0.3;
        Max = 0.3;
      })
      (ladspa "${swh}/decimator_1202.so" "decimator" {
        "Bit depth" = 4.0;
        "Sample rate (Hz)" = 22050.0;
      })
      (builtin "linear" { Mult = 1.5; })
    ];
  }
  {
    # Rubber Band's live shifter: clean, but adds 59 ms.
    name = "pitch-up";
    chain = [
      (ladspa "${rubberband}" "rubberband-live-pitchshifter-mono" { Semitones = 5.0; })
    ];
  }
  {
    name = "pitch-down";
    chain = [
      (ladspa "${rubberband}" "rubberband-live-pitchshifter-mono" { Semitones = -5.0; })
    ];
  }
  {
    # Ring modulation by a low sine (the Dalek trick), then a short metallic comb.
    name = "robot";
    chain = [
      (ladspa "${swh}/ringmod_1188.so" "ringmod_1i1o1l" {
        "Modulation depth (0=none, 1=AM, 2=RM)" = 2.0;
        "Frequency (Hz)" = 45.0;
      })
      (ladspa "${swh}/comb_1190.so" "comb" {
        "Band separation (Hz)" = 180.0;
        "Feedback" = 0.5;
      })
    ];
  }
  {
    # Walkie-talkie: narrower band, overdrive, crushed bits, squashed, hiss.
    name = "radio";
    chain = [
      (builtin "bq_highpass" {
        Freq = 500.0;
        Q = 0.707;
      })
      (builtin "bq_highpass" {
        Freq = 500.0;
        Q = 0.707;
      })
      (builtin "bq_lowpass" {
        Freq = 2400.0;
        Q = 0.707;
      })
      (builtin "bq_lowpass" {
        Freq = 2400.0;
        Q = 0.707;
      })
      (ladspa "${swh}/foverdrive_1196.so" "foverdrive" { "Drive level" = 2.0; })
      (ladspa "${swh}/decimator_1202.so" "decimator" {
        "Bit depth" = 8.0;
        "Sample rate (Hz)" = 16000.0;
      })
      (ladspa "${swh}/sc4m_1916.so" "sc4m" {
        "Attack time (ms)" = 1.5;
        "Release time (ms)" = 50.0;
        "Threshold level (dB)" = -30.0;
        "Ratio (1:n)" = 20.0;
        "Makeup gain (dB)" = 18.0;
      })
      (ladspa "${tap}/tap_pinknoise.so" "tap_pinknoise" {
        "Fractal Dimension" = 0.2;
        "Noise Level [dB]" = -34.0;
      })
    ];
  }
  {
    # pitch-down by swh's AM shifter: rougher, but 3 ms instead of 59.
    name = "pitch-down-fast";
    chain = [
      (ladspa "${swh}/am_pitchshift_1433.so" "amPitchshift" { "Pitch shift" = 0.75; })
    ];
  }
]
