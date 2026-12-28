/* Track 3.4: Pure-C WinCE ARM AAPCS vtable shim for 3-Preset Cofano Sound Moods
 * (HS_ENTAUDIOMASTERWRAPPER.DLL 0x10003584, 25-slot vtable @ 0x10001068, STATIC, zero msvcr* CRT, Rule-9 gated).
 *
 * IentAudioMaster_API_cmd exposes individual single-value setters (bass/mid/treble/loudness/SCV/DND) using
 * plain ARM AAPCS virtual dispatch (r0 = this, r1 = int value). Each vtable slot is passed in CofanoAudioSlots
 * (set a slot to -1 to skip any unverified method) so this shim NEVER assumes an unverified multi-arg signature.
 */
#include <stdint.h>

typedef struct {
    int8_t bass;      /* -9 .. +9 (50 Hz Q=0.5) */
    int8_t mid;       /* -9 .. +9 (1 kHz Q=1.0) */
    int8_t treble;    /* -9 .. +9 (10 kHz Q=0.5) */
    uint8_t loudness; /* 0 or 1 */
    uint8_t scv;      /* speed-compensated volume 0..3 */
} CofanoSoundMood;

typedef struct {
    int bass_slot;
    int mid_slot;
    int treble_slot;
    int loudness_slot;
    int scv_slot;
} CofanoAudioSlots;

/* 0 = Autostrada (SCV high, clear mids), 1 = Notte (warm bass, soft treble), 2 = Voce (mid-boost) */
static const CofanoSoundMood MOODS[3] = {
    {  2,  1,  2, 1, 3 }, /* Autostrada */
    {  3,  0, -2, 1, 1 }, /* Notte */
    { -2,  4,  1, 0, 2 }  /* Voce */
};

static const char *const MOOD_NAMES[3] = { "Autostrada", "Notte", "Voce" };

#ifdef _MSC_VER
#define COFANO_CALL __cdecl
#else
#define COFANO_CALL
#endif

typedef int (COFANO_CALL *vtable_set_int_fn)(void *self, int value);

int cofano_mood_count(void) { return 3; }

const char *cofano_mood_name(int preset) {
    return (preset >= 0 && preset < 3) ? MOOD_NAMES[preset] : "";
}

int cofano_get_mood(int preset, CofanoSoundMood *out) {
    if (preset < 0 || preset >= 3 || !out) return -1;
    *out = MOODS[preset];
    return 0;
}

static int invoke_slot(void *self, void **vtable, int slot, int value) {
    if (slot < 0) return 0; /* intentionally skipped */
    if (!vtable[slot]) return -2;
    vtable_set_int_fn fn = (vtable_set_int_fn)vtable[slot];
    return fn(self, value);
}

/* Standard ARM AAPCS per-setter vtable dispatch: r0 = this, r1 = value. Returns 0 on success, <0 or setter rc on error. */
int cofano_apply_mood(void *audio_master_this, const CofanoAudioSlots *slots, int preset) {
    if (!audio_master_this || !slots || preset < 0 || preset >= 3) return -1;
    void **vtable = *(void ***)audio_master_this;
    if (!vtable) return -2;
    const CofanoSoundMood *m = &MOODS[preset];
    int rc;
    if ((rc = invoke_slot(audio_master_this, vtable, slots->bass_slot, m->bass)) != 0) return rc;
    if ((rc = invoke_slot(audio_master_this, vtable, slots->mid_slot, m->mid)) != 0) return rc;
    if ((rc = invoke_slot(audio_master_this, vtable, slots->treble_slot, m->treble)) != 0) return rc;
    if ((rc = invoke_slot(audio_master_this, vtable, slots->loudness_slot, m->loudness)) != 0) return rc;
    if ((rc = invoke_slot(audio_master_this, vtable, slots->scv_slot, m->scv)) != 0) return rc;
    return 0;
}

#ifdef _WIN32_WCE
#include <windows.h>
typedef void *(COFANO_CALL *get_instance_fn)(void);
/* Resolves HS_ENTAUDIOMASTERWRAPPER.DLL::getInstance() dynamically with zero C++ CRT dependency. */
void *cofano_get_audio_master(const wchar_t *export_name) {
    if (!export_name) return NULL;
    HMODULE mod = LoadLibraryW(L"HS_ENTAUDIOMASTERWRAPPER.DLL");
    if (!mod) return NULL;
    get_instance_fn fn = (get_instance_fn)GetProcAddressW(mod, export_name);
    return fn ? fn() : NULL;
}
#endif
