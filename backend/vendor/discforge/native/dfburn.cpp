// dfburn.exe - DiscForge Studio disc burning helper.
// Talks to the Windows Image Mastering API v2 (IMAPI2) directly and prints one JSON
// object per line on stdout so the app can show live progress.
//
//   dfburn list
//   dfburn burn  <image.iso> <recorderUniqueId|index> [--verification none|quick|full] [--speed-sectors N | --speed X] [--no-eject] [--allow-nonblank]
//   dfburn erase <recorderUniqueId|index> [--full]
//
// While burning, writing the line "cancel" to stdin asks IMAPI2 to stop.
#define UNICODE
#define _UNICODE
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <ole2.h>
#include <oleauto.h>
#include <ocidl.h>
#include <shlwapi.h>
#include <imapi2.h>
#include <imapi2error.h>
#include <stdio.h>
#include <string>
#include <vector>
#include <cctype>
#include <mutex>
#include <atomic>
#include <thread>
#include "dvd_dl_tests.h"
#include "scsi_safety_tests.h"
#include "burn_completion_tests.h"

static const GUID FilmDiskBurnEvents = {0x2735413C, 0x7F64, 0x5B0F, {0x8F, 0x00, 0x5D, 0x77, 0xAF, 0xBE, 0x26, 0x1E}};
static const GUID FilmDiskEraseEvents = {0x2735413A, 0x7F64, 0x5B0F, {0x8F, 0x00, 0x5D, 0x77, 0xAF, 0xBE, 0x26, 0x1E}};

static CRITICAL_SECTION g_out;

// ------------------------------------------------------------------ output helpers
static std::string utf8(const wchar_t *w) {
  if (!w) return "";
  int n = WideCharToMultiByte(CP_UTF8, 0, w, -1, nullptr, 0, nullptr, nullptr);
  std::string s(n > 0 ? n : 0, '\0');
  if (n > 1) WideCharToMultiByte(CP_UTF8, 0, w, -1, &s[0], n, nullptr, nullptr);
  if (n > 0) s.resize(n - 1);
  return s;
}
static std::string jstr(const std::string &s) {
  std::string o = "\"";
  for (unsigned char c : s) {
    if (c == '"' || c == '\\') { o += '\\'; o += (char)c; }
    else if (c == '\n') o += "\\n";
    else if (c == '\r') o += "\\r";
    else if (c == '\t') o += "\\t";
    else if (c < 0x20) { char b[8]; sprintf(b, "\\u%04x", c); o += b; }
    else o += (char)c;
  }
  return o + "\"";
}
static std::string jstr(const wchar_t *w) { return jstr(utf8(w)); }
static void emit(const std::string &line) {
  EnterCriticalSection(&g_out);
  fputs(line.c_str(), stdout);
  fputc('\n', stdout);
  fflush(stdout);
  LeaveCriticalSection(&g_out);
}

static std::string hrText(HRESULT hr) {
  switch (hr) {
    case (HRESULT)0xC0AA0211: return "Der interne Name fuer den Laufwerkszugriff ist ungueltig. FilmDisk-Brennmodul aktualisieren.";
    case E_IMAPI_REQUEST_CANCELLED: return "Der Vorgang wurde abgebrochen.";
    case E_IMAPI_BURN_VERIFICATION_FAILED: return "Die gebrannten Daten haben die Pruefung nicht bestanden. Die Disc ist nicht als fehlerfrei bestaetigt.";
    case E_IMAPI_RECORDER_MEDIA_NO_MEDIA: return "Kein Datentraeger im Brenner.";
    case E_IMAPI_RECORDER_MEDIA_INCOMPATIBLE: return "Der Datentraeger ist mit diesem Brenner nicht kompatibel.";
    case E_IMAPI_RECORDER_MEDIA_UPSIDE_DOWN: return "Der Datentraeger ist verkehrt herum eingelegt.";
    case E_IMAPI_RECORDER_MEDIA_BECOMING_READY: return "Das Laufwerk wird noch bereit. Bitte warten.";
    case E_IMAPI_RECORDER_MEDIA_FORMAT_IN_PROGRESS: return "Der Datentraeger wird gerade formatiert.";
    case E_IMAPI_RECORDER_MEDIA_BUSY: return "Das Laufwerk fuehrt noch einen laengeren Vorgang aus.";
    case E_IMAPI_RECORDER_COMMAND_TIMEOUT: return "Zeitueberschreitung beim Brenner: Ein Laufwerksbefehl wurde nicht rechtzeitig abgeschlossen. Ursache noch ungeklaert; Laufwerk, Verbindung und Medium pruefen. Kein bestaetigter Buffer-underrun-Fehler.";
    case E_IMAPI_RECORDER_MEDIA_SPEED_MISMATCH: return "Die Geschwindigkeit des Mediums ist mit dem Laufwerk nicht kompatibel.";
    case E_IMAPI_RECORDER_LOCKED: return "Ein anderes Programm hat den Brenner exklusiv gesperrt.";
    case E_IMAPI_RECORDER_INVALID_RESPONSE_FROM_DEVICE: return "Das Laufwerk hat eine ungueltige Antwort geliefert.";
    case E_IMAPI_LOSS_OF_STREAMING: return "Der Brenner erhielt den Datenstrom nicht schnell genug (Buffer underrun). Quelle und Verbindung pruefen; eine niedrigere unterstuetzte Schreibgeschwindigkeit kann helfen.";
    case E_IMAPI_UNEXPECTED_RESPONSE_FROM_DEVICE: return "Das Laufwerk meldet einen nicht behebbaren Fehler.";
    case E_IMAPI_DF2DATA_WRITE_IN_PROGRESS: return "Auf diesem Laufwerk laeuft bereits ein Brennvorgang.";
    case E_IMAPI_DF2DATA_INVALID_MEDIA_STATE: return "Der Datentraeger befindet sich nicht im erforderlichen Zustand.";
    case E_IMAPI_DF2DATA_STREAM_NOT_SUPPORTED: return "Der Abbild-Stream wird vom Brennmodul nicht unterstuetzt.";
    case E_IMAPI_DF2DATA_STREAM_TOO_LARGE_FOR_CURRENT_MEDIA: return "Das Abbild ist zu gross fuer den eingelegten Datentraeger.";
    case E_IMAPI_DF2DATA_MEDIA_NOT_BLANK: return "Der Datentraeger ist bereits beschrieben. Einen leeren Rohling verwenden.";
    case E_IMAPI_DF2DATA_MEDIA_IS_NOT_SUPPORTED: return "Dieser Datentraegertyp wird fuer das Brennen nicht unterstuetzt.";
    case E_IMAPI_DF2DATA_RECORDER_NOT_SUPPORTED: return "Der Brenner unterstuetzt die fuer dieses Disc-Format benoetigten Funktionen nicht.";
  }
  wchar_t *msg = nullptr;
  FormatMessageW(FORMAT_MESSAGE_ALLOCATE_BUFFER | FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, nullptr, hr, 0, (LPWSTR)&msg, 0, nullptr);
  std::string s = msg ? utf8(msg) : "";
  if (msg) LocalFree(msg);
  while (!s.empty() && (s.back() == '\n' || s.back() == '\r' || s.back() == ' ')) s.pop_back();
  char b[32]; sprintf(b, " (0x%08X)", (unsigned)hr);
  return (s.empty() ? std::string("Windows disc burning error") : s) + b;
}

struct ComError {
  HRESULT hr; std::string msg;
};
[[noreturn]] static void fail(HRESULT hr, const std::string &where, const std::string &desc = "") {
  std::string m = desc.empty() ? hrText(hr) : desc;
  throw ComError{hr, m + (where.empty() ? "" : " [" + where + "]")};
}

// ------------------------------------------------------------------ late-bound IDispatch
struct Disp {
  IDispatch *p = nullptr;
  Disp() {}
  explicit Disp(IDispatch *d) : p(d) {}
  Disp(const Disp &o) : p(o.p) { if (p) p->AddRef(); }
  Disp &operator=(const Disp &o) { if (o.p) o.p->AddRef(); if (p) p->Release(); p = o.p; return *this; }
  ~Disp() { if (p) p->Release(); }

  static Disp create(const wchar_t *progId) {
    CLSID clsid;
    HRESULT hr = CLSIDFromProgID(progId, &clsid);
    if (FAILED(hr)) fail(hr, utf8(progId), "Windows disc burning (IMAPI2) is not available on this PC");
    IDispatch *d = nullptr;
    hr = CoCreateInstance(clsid, nullptr, CLSCTX_ALL, IID_IDispatch, (void **)&d);
    if (FAILED(hr)) fail(hr, utf8(progId));
    return Disp(d);
  }
  DISPID id(const wchar_t *name) const {
    DISPID did; LPOLESTR n = (LPOLESTR)name;
    HRESULT hr = p->GetIDsOfNames(IID_NULL, &n, 1, LOCALE_USER_DEFAULT, &did);
    if (FAILED(hr)) fail(hr, utf8(name));
    return did;
  }
  // args are given in natural order
  VARIANT invoke(const wchar_t *name, WORD flags, std::vector<VARIANT> args = {}) const {
    DISPID did = id(name);
    std::vector<VARIANT> rev(args.rbegin(), args.rend());
    DISPPARAMS dp = {rev.empty() ? nullptr : rev.data(), nullptr, (UINT)rev.size(), 0};
    DISPID put = DISPID_PROPERTYPUT;
    if (flags & (DISPATCH_PROPERTYPUT | DISPATCH_PROPERTYPUTREF)) { dp.rgdispidNamedArgs = &put; dp.cNamedArgs = 1; }
    VARIANT res; VariantInit(&res);
    EXCEPINFO ei; memset(&ei, 0, sizeof ei);
    UINT argErr = 0;
    HRESULT hr = p->Invoke(did, IID_NULL, LOCALE_USER_DEFAULT, flags, &dp, (flags & (DISPATCH_PROPERTYPUT | DISPATCH_PROPERTYPUTREF)) ? nullptr : &res, &ei, &argErr);
    if (hr == DISP_E_EXCEPTION) {
      HRESULT real = ei.scode ? ei.scode : (HRESULT)ei.wCode;
      std::string desc;
      // prefer our friendly text for known IMAPI codes
      std::string friendly = hrText(real);
      if (friendly.find("(0x") == std::string::npos) desc = friendly;
      else if (ei.bstrDescription) desc = utf8(ei.bstrDescription);
      SysFreeString(ei.bstrDescription); SysFreeString(ei.bstrSource); SysFreeString(ei.bstrHelpFile);
      fail(real, utf8(name), desc);
    }
    if (FAILED(hr)) fail(hr, utf8(name));
    return res;
  }
  VARIANT get(const wchar_t *name) const { return invoke(name, DISPATCH_PROPERTYGET | DISPATCH_METHOD); }
  VARIANT call(const wchar_t *name, std::vector<VARIANT> args = {}) const { return invoke(name, DISPATCH_METHOD, args); }
  void put(const wchar_t *name, VARIANT v) const { invoke(name, DISPATCH_PROPERTYPUT, {v}); }
  void putRef(const wchar_t *name, VARIANT v) const {
    try { invoke(name, DISPATCH_PROPERTYPUTREF, {v}); }
    catch (ComError &) { invoke(name, DISPATCH_PROPERTYPUT, {v}); }
  }
  long long getInt(const wchar_t *name) const {
    VARIANT v = get(name); VARIANT o; VariantInit(&o);
    long long r = 0;
    if (SUCCEEDED(VariantChangeType(&o, &v, 0, VT_I8))) r = o.llVal;
    VariantClear(&v); VariantClear(&o);
    return r;
  }
  bool getBool(const wchar_t *name) const { VARIANT v = get(name); bool b = v.vt == VT_BOOL ? v.boolVal != VARIANT_FALSE : getIntFrom(v) != 0; VariantClear(&v); return b; }
  static long long getIntFrom(VARIANT &v) { VARIANT o; VariantInit(&o); long long r = 0; if (SUCCEEDED(VariantChangeType(&o, &v, 0, VT_I8))) r = o.llVal; VariantClear(&o); return r; }
  std::string getStr(const wchar_t *name) const {
    VARIANT v = get(name); std::string s;
    if (v.vt == VT_BSTR) s = utf8(v.bstrVal);
    VariantClear(&v);
    return s;
  }
};

static VARIANT vStr(const wchar_t *s) { VARIANT v; VariantInit(&v); v.vt = VT_BSTR; v.bstrVal = SysAllocString(s); return v; }
static VARIANT vBool(bool b) { VARIANT v; VariantInit(&v); v.vt = VT_BOOL; v.boolVal = b ? VARIANT_TRUE : VARIANT_FALSE; return v; }
static VARIANT vI4(long n) { VARIANT v; VariantInit(&v); v.vt = VT_I4; v.lVal = n; return v; }
static VARIANT vDisp(IDispatch *d) { VARIANT v; VariantInit(&v); v.vt = VT_DISPATCH; v.pdispVal = d; return v; }  // borrowed
static VARIANT vUnk(IUnknown *u) { VARIANT v; VariantInit(&v); v.vt = VT_UNKNOWN; v.punkVal = u; return v; }        // borrowed
static std::string trim(std::string s) { while (!s.empty() && s.back() == ' ') s.pop_back(); size_t i = 0; while (i < s.size() && s[i] == ' ') i++; return s.substr(i); }

static std::vector<std::string> safeArrayStrings(VARIANT &v) {
  std::vector<std::string> out;
  if (!(v.vt & VT_ARRAY) || !v.parray) return out;
  SAFEARRAY *sa = v.parray;
  LONG lo = 0, hi = -1;
  SafeArrayGetLBound(sa, 1, &lo); SafeArrayGetUBound(sa, 1, &hi);
  VARTYPE vt; SafeArrayGetVartype(sa, &vt);
  for (LONG i = lo; i <= hi; i++) {
    if (vt == VT_VARIANT) {
      VARIANT e; VariantInit(&e);
      if (SUCCEEDED(SafeArrayGetElement(sa, &i, &e))) {
        VARIANT s; VariantInit(&s);
        if (SUCCEEDED(VariantChangeType(&s, &e, 0, VT_BSTR))) out.push_back(utf8(s.bstrVal));
        VariantClear(&s); VariantClear(&e);
      }
    } else if (vt == VT_BSTR) {
      BSTR b = nullptr;
      if (SUCCEEDED(SafeArrayGetElement(sa, &i, &b))) { out.push_back(utf8(b)); SysFreeString(b); }
    } else if (vt == VT_I4 || vt == VT_INT) {
      LONG n = 0;
      if (SUCCEEDED(SafeArrayGetElement(sa, &i, &n))) out.push_back(std::to_string(n));
    }
  }
  return out;
}

static const char *mediaName(long t) {
  switch (t) {
    case 0: return "Unknown"; case 1: return "CD-ROM"; case 2: return "CD-R"; case 3: return "CD-RW";
    case 4: return "DVD-ROM"; case 5: return "DVD-RAM"; case 6: return "DVD+R"; case 7: return "DVD+RW";
    case 8: return "DVD+R DL"; case 9: return "DVD-R"; case 10: return "DVD-RW"; case 11: return "DVD-R DL";
    case 12: return "Disk"; case 13: return "DVD+RW DL"; case 14: return "HD DVD-ROM"; case 15: return "HD DVD-R";
    case 16: return "HD DVD-RAM"; case 17: return "BD-ROM"; case 18: return "BD-R"; case 19: return "BD-RE";
  }
  return "Disc";
}
static bool rewritable(long t) { return t == 3 || t == 5 || t == 7 || t == 10 || t == 13 || t == 19; }

// ------------------------------------------------------------------ recorders
static std::vector<std::wstring> recorderIds() {
  Disp dm = Disp::create(L"IMAPI2.MsftDiscMaster2");
  long n = (long)dm.getInt(L"Count");
  std::vector<std::wstring> ids;
  for (long i = 0; i < n; i++) {
    VARIANT v = dm.invoke(L"Item", DISPATCH_PROPERTYGET | DISPATCH_METHOD, {vI4(i)});
    if (v.vt == VT_BSTR) ids.push_back(v.bstrVal);
    VariantClear(&v);
  }
  return ids;
}
static Disp openRecorder(const std::wstring &idOrIndex) {
  std::wstring id = idOrIndex;
  auto ids = recorderIds();
  if (ids.empty()) fail(E_FAIL, "", "No disc burner was found on this PC.");
  bool numeric = !id.empty() && id.size() < 4;
  for (wchar_t c : id) if (c < L'0' || c > L'9') numeric = false;
  if (id.empty()) id = ids[0];
  else if (numeric) { size_t k = _wtoi(id.c_str()); if (k >= ids.size()) fail(E_INVALIDARG, "", "That burner is no longer connected."); id = ids[k]; }
  else if((id.size()==2||id.size()==3)&&id[1]==L':') {
    auto wanted=(wchar_t)towupper(id[0]);
    for(auto& candidate:ids) {
      auto probe=Disp::create(L"IMAPI2.MsftDiscRecorder2");auto value=vStr(candidate.c_str());probe.call(L"InitializeDiscRecorder",{value});VariantClear(&value);
      auto paths=probe.get(L"VolumePathNames");auto names=safeArrayStrings(paths);VariantClear(&paths);
      for(auto& path:names)if(path.size()>=2&&path[1]==':'&&towupper((wchar_t)path[0])==wanted)return probe;
    }
    fail(E_INVALIDARG,"","Das ausgewaehlte optische Laufwerk wurde nicht gefunden.");
  }
  Disp rec = Disp::create(L"IMAPI2.MsftDiscRecorder2");
  VARIANT a = vStr(id.c_str());
  rec.call(L"InitializeDiscRecorder", {a});
  VariantClear(&a);
  return rec;
}

// Read-only fallback: UNKNOWN media type alone must never mean "empty".
static filmdisk::MediaPresence probeMediaPresence(const Disp& recorder) {
  IDiscRecorder2Ex* ex=nullptr;auto hr=recorder.p->QueryInterface(__uuidof(IDiscRecorder2Ex),(void**)&ex);
  if(FAILED(hr))return filmdisk::MediaPresence::Unknown;
  BYTE cdb[6]={},sense[18]={};hr=ex->SendCommandNoData(cdb,6,sense,5);ex->Release();
  return filmdisk::mediaPresence(SUCCEEDED(hr),hr==E_IMAPI_RECORDER_MEDIA_NO_MEDIA,filmdisk::decodeSense(sense,18));
}
static int cmdList() {
  auto ids = recorderIds();
  std::string out = "{\"type\":\"burners\",\"burners\":[";
  for (size_t i = 0; i < ids.size(); i++) {
    std::string item;
    try {
      Disp rec = Disp::create(L"IMAPI2.MsftDiscRecorder2");
      VARIANT a = vStr(ids[i].c_str());
      rec.call(L"InitializeDiscRecorder", {a});
      VariantClear(&a);
      std::string name = trim(rec.getStr(L"VendorId")) + " " + trim(rec.getStr(L"ProductId"));
      VARIANT vp = rec.get(L"VolumePathNames");
      auto paths = safeArrayStrings(vp); VariantClear(&vp);
      std::string letters; for (auto &p : paths) { if (!letters.empty()) letters += ","; letters += p; }
      VARIANT pr = rec.get(L"SupportedProfiles");
      auto profiles = safeArrayStrings(pr); VariantClear(&pr);
      long media = -1; long long freeB = 0, totalB = 0; bool blank = false, supported = false, present = false, stateKnown = false;
      std::vector<std::string> speeds; long curSpeed = 0;
      try {
        Disp fmt = Disp::create(L"IMAPI2.MsftDiscFormat2Data");
        fmt.putRef(L"Recorder", vDisp(rec.p));
        try { media = (long)fmt.getInt(L"CurrentPhysicalMediaType"); present = media > 0; stateKnown = present; }
        catch (ComError &e) { if (e.hr == E_IMAPI_RECORDER_MEDIA_NO_MEDIA) stateKnown = true; }
        VARIANT sup = fmt.call(L"IsCurrentMediaSupported", {vDisp(rec.p)});
        supported = sup.vt == VT_BOOL && sup.boolVal != VARIANT_FALSE; VariantClear(&sup);
        if (supported) {
          present = true; stateKnown = true;
          media = (long)fmt.getInt(L"CurrentPhysicalMediaType");
          blank = fmt.getBool(L"MediaHeuristicallyBlank");
          freeB = fmt.getInt(L"FreeSectorsOnMedia") * 2048LL;
          totalB = fmt.getInt(L"TotalSectorsOnMedia") * 2048LL;
          try {
            VARIANT sp = fmt.get(L"SupportedWriteSpeeds");
            speeds = safeArrayStrings(sp); VariantClear(&sp);
          } catch (ComError &) {}
          try { curSpeed = (long)fmt.getInt(L"CurrentWriteSpeed"); } catch (ComError &) {}
        }
      } catch (ComError &e) { if (e.hr == E_IMAPI_RECORDER_MEDIA_NO_MEDIA) { present = false; stateKnown = true; } }
      if(!present&&!stateKnown) {
        auto presence=probeMediaPresence(rec);
        stateKnown=presence!=filmdisk::MediaPresence::Unknown;
        present=presence==filmdisk::MediaPresence::Present;
      }
      std::string mname = present ? mediaName(media) : stateKnown ? "No disc" : "Drive not ready";
      if (present && !blank) mname += " (not blank)";
      item = "{\"index\":" + std::to_string(i) + ",\"id\":" + jstr(ids[i].c_str()) + ",\"name\":" + jstr(trim(name)) +
             ",\"letter\":" + jstr(letters) + ",\"media\":" + std::to_string(media) + ",\"mediaName\":" + jstr(mname) +
             ",\"mediaPresent\":" + (present ? "true" : "false") + ",\"blank\":" + (blank ? "true" : "false") +
             ",\"mediaSupported\":" + (supported ? "true" : "false") + ",\"mediaStateKnown\":" + (stateKnown ? "true" : "false") +
             ",\"rewritable\":" + (present && rewritable(media) ? "true" : "false") +
             ",\"free\":" + std::to_string(freeB) + ",\"total\":" + std::to_string(totalB) + ",\"profiles\":[";
      for (size_t k = 0; k < profiles.size(); k++) item += (k ? "," : "") + profiles[k];
      item += "],\"speeds\":[";
      for (size_t k = 0; k < speeds.size(); k++) item += (k ? "," : "") + speeds[k];
      item += "],\"currentSpeed\":" + std::to_string(curSpeed) + "}";
    } catch (ComError &e) {
      item = "{\"index\":" + std::to_string(i) + ",\"id\":" + jstr(ids[i].c_str()) + ",\"name\":\"Disc burner\",\"letter\":\"\",\"media\":-1,\"mediaName\":" + jstr(e.msg) + ",\"mediaPresent\":false,\"mediaSupported\":false,\"mediaStateKnown\":false,\"blank\":false,\"rewritable\":false,\"free\":0,\"total\":0,\"profiles\":[],\"speeds\":[],\"currentSpeed\":0}";
    }
    out += (i ? "," : "") + item;
  }
  emit(out + "]}");
  return 0;
}

// ------------------------------------------------------------------ event sinks
struct Sink : public IDispatch {
  LONG refs = 1;
  GUID iid;
  bool erase;
  DWORD start = GetTickCount();
  Sink(const GUID &g, bool e) : iid(g), erase(e) {}
  HRESULT STDMETHODCALLTYPE QueryInterface(REFIID r, void **o) override {
    if (IsEqualIID(r, IID_IUnknown) || IsEqualIID(r, IID_IDispatch) || IsEqualIID(r, iid)) { *o = this; AddRef(); return S_OK; }
    *o = nullptr; return E_NOINTERFACE;
  }
  ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&refs); }
  ULONG STDMETHODCALLTYPE Release() override { LONG r = InterlockedDecrement(&refs); if (!r) delete this; return r; }
  HRESULT STDMETHODCALLTYPE GetTypeInfoCount(UINT *n) override { *n = 0; return S_OK; }
  HRESULT STDMETHODCALLTYPE GetTypeInfo(UINT, LCID, ITypeInfo **) override { return E_NOTIMPL; }
  HRESULT STDMETHODCALLTYPE GetIDsOfNames(REFIID, LPOLESTR *, UINT, LCID, DISPID *) override { return E_NOTIMPL; }
  HRESULT STDMETHODCALLTYPE Invoke(DISPID id, REFIID, LCID, WORD, DISPPARAMS *dp, VARIANT *, EXCEPINFO *, UINT *) override {
    if (id != 0x200 || !dp) return S_OK;
    try {
      if (erase) {
        // Update(object, elapsedSeconds, estimatedTotalSeconds) -> reversed order in rgvarg
        if (dp->cArgs >= 3) {
          long long el = Disp::getIntFrom(dp->rgvarg[1]), tot = Disp::getIntFrom(dp->rgvarg[0]);
          double f = tot > 0 ? (double)el / tot : 0; if (f > 0.99) f = 0.99;
          char b[200]; sprintf(b, "{\"type\":\"progress\",\"phase\":\"erasing\",\"fraction\":%.4f,\"elapsed\":%lld,\"remaining\":%lld}", f, el, tot > el ? tot - el : 0);
          emit(b);
        }
        return S_OK;
      }
      if (dp->cArgs < 2) return S_OK;
      VARIANT &pv = dp->rgvarg[0];
      IDispatch *pd = (pv.vt == VT_DISPATCH) ? pv.pdispVal : (pv.vt == (VT_DISPATCH | VT_BYREF) && pv.ppdispVal ? *pv.ppdispVal : nullptr);
      if (!pd) return S_OK;
      pd->AddRef();
      Disp a(pd);
      long action = (long)a.getInt(L"CurrentAction");
      long long el = a.getInt(L"ElapsedTime"), rem = a.getInt(L"RemainingTime");
      long long startLba = a.getInt(L"StartLba"), count = a.getInt(L"SectorCount"), last = a.getInt(L"LastWrittenLba");
      long long done = last - startLba; if (done < 0) done = 0;
      long long used = 0, freeb = 0;
      try { used = a.getInt(L"UsedSystemBuffer"); freeb = a.getInt(L"FreeSystemBuffer"); } catch (ComError &) {}
      static const char *phases[] = {"validating", "formatting", "initializing", "calibrating", "writing", "finalizing", "completed", "verifying"};
      const char *ph = (action >= 0 && action <= 7) ? phases[action] : "working";
      double f = 0;
      if (action == 4 && count > 0) f = (double)done / count;
      else if (action >= 5) f = 1;
      char b[400];
      sprintf(b, "{\"type\":\"progress\",\"phase\":\"%s\",\"fraction\":%.4f,\"sectorsDone\":%lld,\"sectors\":%lld,\"bytesDone\":%lld,\"bytes\":%lld,\"elapsed\":%lld,\"remaining\":%lld,\"buffer\":%d}",
              ph, f, done, count, done * 2048LL, count * 2048LL, el, rem, (used + freeb) > 0 ? (int)(100 * used / (used + freeb)) : -1);
      emit(b);
    } catch (ComError &) {}
    return S_OK;
  }
};

static DWORD advise(const Disp &src, Sink *sink, IConnectionPoint **cpOut) {
  IConnectionPointContainer *cpc = nullptr;
  DWORD cookie = 0;
  *cpOut = nullptr;
  if (SUCCEEDED(src.p->QueryInterface(IID_IConnectionPointContainer, (void **)&cpc)) && cpc) {
    IConnectionPoint *cp = nullptr;
    if (SUCCEEDED(cpc->FindConnectionPoint(sink->iid, &cp)) && cp) {
      if (SUCCEEDED(cp->Advise(sink, &cookie))) *cpOut = cp; else cp->Release();
    }
    cpc->Release();
  }
  if (!*cpOut) emit("{\"type\":\"log\",\"message\":\"Live progress events are not available; progress will be estimated.\"}");
  return cookie;
}

// ------------------------------------------------------------------ cancel via stdin
static Disp g_cancelTarget;
static std::mutex g_cancelMutex;
static volatile LONG g_cancelled = 0;
static std::atomic<bool> g_protectedFinalization{false};
static void setCancelTarget(const Disp* target) {std::lock_guard<std::mutex> guard(g_cancelMutex);g_cancelTarget=target?*target:Disp();}
static void requestCancelWrite() {std::lock_guard<std::mutex> guard(g_cancelMutex);if(!g_protectedFinalization&&g_cancelTarget.p)g_cancelTarget.call(L"CancelWrite");}
static bool beginProtectedFinalization() {std::lock_guard<std::mutex> guard(g_cancelMutex);if(g_protectedFinalization)return false;g_protectedFinalization=true;g_cancelTarget=Disp();return true;}
static DWORD WINAPI stdinWatcher(LPVOID) {
  CoInitializeEx(nullptr, COINIT_MULTITHREADED);
  HANDLE h = GetStdHandle(STD_INPUT_HANDLE);
  char buf[256]; DWORD n;
  std::string acc;
  while (ReadFile(h, buf, sizeof buf, &n, nullptr) && n) {
    acc.append(buf, n);
    if (acc.find("cancel") != std::string::npos) {
      InterlockedExchange(&g_cancelled, 1);
      emit("{\"type\":\"log\",\"message\":\"Cancelling...\"}");
      try {requestCancelWrite();} catch (ComError &) {}
      break;
    }
  }
  return 0;
}

static std::string argVal(int argc, wchar_t **argv, const wchar_t *flag) {
  for (int i = 0; i < argc - 1; i++) if (!wcscmp(argv[i], flag)) return utf8(argv[i + 1]);
  return "";
}
static bool hasFlag(int argc, wchar_t **argv, const wchar_t *flag) {
  for (int i = 0; i < argc; i++) if (!wcscmp(argv[i], flag)) return true;
  return false;
}
static bool ejectOption(int argc,wchar_t** argv) {return !hasFlag(argc,argv,L"--no-eject");}

// Pure parsing: validate before creating any recorder or accessing a disc.
static IMAPI_BURN_VERIFICATION_LEVEL verificationOption(int argc, wchar_t **argv) {
  IMAPI_BURN_VERIFICATION_LEVEL result = IMAPI_BURN_VERIFICATION_QUICK;
  bool selected = false;
  for (int i = 2; i < argc; ++i) {
    if (!wcscmp(argv[i], L"--verify")) {
      if (selected) fail(E_INVALIDARG, "", "Conflicting verification options.");
      selected = true; result = IMAPI_BURN_VERIFICATION_FULL;
    } else if (!wcscmp(argv[i], L"--verification")) {
      if (selected || i + 1 >= argc) fail(E_INVALIDARG, "", "Expected one verification level: none, quick or full.");
      selected = true; const wchar_t *value = argv[++i];
      if (!wcscmp(value, L"none")) result = IMAPI_BURN_VERIFICATION_NONE;
      else if (!wcscmp(value, L"quick")) result = IMAPI_BURN_VERIFICATION_QUICK;
      else if (!wcscmp(value, L"full")) result = IMAPI_BURN_VERIFICATION_FULL;
      else fail(E_INVALIDARG, "", "Unknown verification level. Use none, quick or full.");
    }
  }
  return result;
}

#include "dvd_dl_windows.h"
#include "native_cancel_tests.h"

static uint32_t dvdNumber(const std::string& value) {
  if(value.empty()||value.size()>10||!std::all_of(value.begin(),value.end(),[](char c){return c>='0'&&c<='9';}))fail(E_INVALIDARG,"DVD-DL","Ungueltige DVD-DL-Sektorzahl.");
  auto n=strtoull(value.c_str(),nullptr,10);if(n>UINT32_MAX)fail(E_INVALIDARG,"DVD-DL","DVD-DL-Sektorzahl zu gross.");return (uint32_t)n;
}
struct DvdBurnOptions { bool present=false;filmdisk::DvdDlPlan plan{};std::string sha; };
static DvdBurnOptions dvdOptions(int argc,wchar_t** argv,uint64_t size) {
  DvdBurnOptions options;int layers=0,hashes=0;
  for(int n=2;n<argc;++n){if(!wcscmp(argv[n],L"--dvd-l0-sectors"))++layers;if(!wcscmp(argv[n],L"--expected-sha256"))++hashes;}
  if(!layers&&!hashes)return options;
  if(layers!=1||hashes!=1)fail(E_INVALIDARG,"DVD-DL","Genau eine Schichtgrenze und eine Master-Pruefsumme sind erforderlich.");
  auto l0=dvdNumber(argVal(argc,argv,L"--dvd-l0-sectors"));options.sha=argVal(argc,argv,L"--expected-sha256");
  if(options.sha.size()!=64||!std::all_of(options.sha.begin(),options.sha.end(),[](unsigned char c){return std::isxdigit(c)!=0;}))fail(E_INVALIDARG,"DVD-DL","Ungueltige Master-Pruefsumme.");
  std::transform(options.sha.begin(),options.sha.end(),options.sha.begin(),[](unsigned char c){return (char)std::tolower(c);});
  if(size/2048>UINT32_MAX)fail(E_INVALIDARG,"DVD-DL","DVD-DL-Abbild zu gross.");options.plan={(uint32_t)(size/2048),l0};options.plan.validate();options.present=true;return options;
}
static int burnDvdDlImage(const Disp& rec,const Disp& format,IStream* stream,const DvdBurnOptions& options,int argc,wchar_t** argv,int verification) {
  std::vector<uint32_t> speeds;auto value=format.get(L"SupportedWriteSpeeds");auto strings=safeArrayStrings(value);VariantClear(&value);
  for(auto& text:strings){auto rate=strtoll(text.c_str(),nullptr,10);if(rate>0&&rate<65536)speeds.push_back((uint32_t)rate);}
  if(speeds.empty())fail(E_FAIL,"DVD-DL","Der Brenner meldet keine unterstuetzte Schreibgeschwindigkeit.");
  auto speed=*std::min_element(speeds.begin(),speeds.end());auto chosen=argVal(argc,argv,L"--speed-sectors");
  if(!chosen.empty())speed=dvdNumber(chosen);
  else if(hasFlag(argc,argv,L"--speed"))fail(E_INVALIDARG,"DVD-DL","DVD-DL: Eine gemeldete Geschwindigkeit in Sektoren pro Sekunde waehlen.");
  if(std::find(speeds.begin(),speeds.end(),speed)==speeds.end())fail(E_INVALIDARG,"DVD-DL","Die gewaehlte Geschwindigkeit wird vom Brenner fuer diesen Rohling nicht unterstuetzt.");
  emit("{\"type\":\"log\",\"message\":"+jstr("DVD+R DL: feste Schichtgrenze "+std::to_string(options.plan.l0)+" Sektoren; Schreibtempo "+std::to_string(speed)+" Sektoren/s. Schichtgrenze und geschlossene Disc werden immer bestaetigt.")+"}");
  WindowsDvdDlDevice device(rec,stream,(LONG)speed,ejectOption(argc,argv));device.beginBurn();
  auto receipt=filmdisk::burnDvdDl(device,options.plan,verification,filmdisk::writeKBpsFromSectors(speed));
  emit("{\"type\":\"layer-break\",\"l0Sectors\":"+std::to_string(receipt.l0)+",\"verified\":true}");
  device.finishBurn();
  emit("{\"type\":\"progress\",\"phase\":\"completed\",\"fraction\":1}");
  emit("{\"type\":\"done\",\"layerBreakVerified\":true,\"nwaVerified\":true,\"speedVerified\":true,\"discClosedVerified\":true,\"verificationLevel\":"+std::to_string(receipt.verificationLevel)+",\"l0Sectors\":"+std::to_string(receipt.l0)+",\"comparedSectors\":"+std::to_string(receipt.comparedSectors)+",\"ejected\":"+(device.ejected()?"true":"false")+",\"completionWarning\":"+jstr(device.ejectWarning())+"}");
  return 0;
}

static int cmdBurn(int argc, wchar_t **argv) {
  if (argc < 4) fail(E_INVALIDARG, "", "usage: dfburn burn <image.iso> <burner>");
  auto verificationLevel = verificationOption(argc, argv);
  const wchar_t *iso = argv[2];
  emit("{\"type\":\"progress\",\"phase\":\"preparing\",\"fraction\":0}");
  WIN32_FILE_ATTRIBUTE_DATA fa;
  if (!GetFileAttributesExW(iso, GetFileExInfoStandard, &fa)) fail(HRESULT_FROM_WIN32(GetLastError()), "", "The ISO file could not be opened: " + utf8(iso));
  long long size = ((long long)fa.nFileSizeHigh << 32) | fa.nFileSizeLow;
  if (size % 2048) fail(E_INVALIDARG, "", "The ISO file is not a valid disc image (its size is not a multiple of 2048 bytes).");
  auto options=dvdOptions(argc,argv,size);auto imageStream=openImageStream(iso);
  STATSTG imageStat={};auto statHr=imageStream->Stat(&imageStat,STATFLAG_NONAME);if(FAILED(statHr))fail(statHr,"ISO-Groesse");
  if(imageStat.cbSize.QuadPart!=(ULONGLONG)size)fail(E_INVALIDARG,"ISO","Das ISO wurde waehrend der Vorbereitung veraendert.");
  const bool dvd=isDvdImage(imageStream.get());
  if(options.present&&!dvd)fail(E_INVALIDARG,"DVD-DL","Der Master ist kein unterstuetztes DVD-Video-Abbild.");
  if(dvd&&size>4700000000LL&&!options.present)fail(E_INVALIDARG,"DVD-DL","DVD-DL braucht eine gepruefte, feste Schichtgrenze und Master-Pruefsumme. Kein automatischer Brennstart.");
  if(options.present){CreateThread(nullptr,0,stdinWatcher,nullptr,0,nullptr);if(streamSha256(imageStream.get(),size)!=options.sha)fail(E_INVALIDARG,"DVD-DL","Die gesperrte ISO stimmt nicht mit dem geprueften Master ueberein. Kein Brennstart.");}

  Disp rec = openRecorder(argv[3]);
  std::string name = trim(rec.getStr(L"VendorId")) + " " + trim(rec.getStr(L"ProductId"));
  emit("{\"type\":\"log\",\"message\":" + jstr("Burner: " + trim(name)) + "}");

  Disp fmt = Disp::create(L"IMAPI2.MsftDiscFormat2Data");
  fmt.putRef(L"Recorder", vDisp(rec.p));
  VARIANT cn = vStr(L"FilmDisk by Digital Audit"); fmt.put(L"ClientName", cn); VariantClear(&cn);

  VARIANT sup = fmt.call(L"IsCurrentMediaSupported", {vDisp(rec.p)});
  bool supported = sup.vt == VT_BOOL && sup.boolVal != VARIANT_FALSE; VariantClear(&sup);
  if (!supported) {
    fail(E_IMAPI_DF2DATA_MEDIA_IS_NOT_SUPPORTED, "", "There is no writable disc in the drive. Insert a blank DVD-R/DVD+R (or BD-R for Blu-ray) and try again.");
  }
  if (!options.present && verificationLevel != IMAPI_BURN_VERIFICATION_NONE) {
    IBurnVerification *verification = nullptr;
    HRESULT verificationHr = fmt.p->QueryInterface(__uuidof(IBurnVerification), (void**)&verification);
    if (FAILED(verificationHr)) fail(verificationHr, "", "The selected burn verification is unavailable on this system.");
    verificationHr = verification->put_BurnVerificationLevel(verificationLevel);
    verification->Release();
    if (FAILED(verificationHr)) fail(verificationHr, "", "Could not enable the selected burn verification.");
  }
  emit("{\"type\":\"log\",\"message\":" + jstr(verificationLevel == IMAPI_BURN_VERIFICATION_FULL ? "Pruefstufe: vollstaendige Datenpruefung." : verificationLevel == IMAPI_BURN_VERIFICATION_QUICK ? "Pruefstufe: Schnellpruefung mit Stichproben." : "Pruefstufe: keine Datenpruefung.") + "}");
  long media = (long)fmt.getInt(L"CurrentPhysicalMediaType");
  bool blank = fmt.getBool(L"MediaHeuristicallyBlank");
  long long freeB = fmt.getInt(L"FreeSectorsOnMedia") * 2048LL;
  char b[300];
  sprintf(b, "{\"type\":\"media\",\"media\":%ld,\"mediaName\":\"%s\",\"blank\":%s,\"free\":%lld,\"size\":%lld}", media, mediaName(media), blank ? "true" : "false", freeB, size);
  emit(b);
  if (!blank && !hasFlag(argc, argv, L"--allow-nonblank")) {
    if (rewritable(media)) fail(E_IMAPI_DF2DATA_MEDIA_NOT_BLANK, "", std::string("The ") + mediaName(media) + " disc is not blank. Use \"Erase rewritable disc\" first, or insert a blank disc.");
    fail(E_IMAPI_DF2DATA_MEDIA_NOT_BLANK, "", std::string("The ") + mediaName(media) + " disc in the drive has already been written to. Insert a blank disc.");
  }
  if (freeB > 0 && size > freeB) {
    char m[200]; sprintf(m, "The image (%.2f GB) is larger than the space on the disc (%.2f GB).", size / 1e9, freeB / 1e9);
    fail(E_IMAPI_DF2DATA_STREAM_TOO_LARGE_FOR_CURRENT_MEDIA, "", m);
  }
  if(options.present)return burnDvdDlImage(rec,fmt,imageStream.get(),options,argc,argv,(int)verificationLevel);
  if(dvd&&media==IMAPI_MEDIA_TYPE_DVDPLUSR_DUALLAYER)fail(E_INVALIDARG,"DVD-DL","DVD-Video auf DVD+R DL erfordert einen geplanten DVD-DL-Master. Fuer ein kleines Abbild einen einschichtigen Rohling verwenden.");

  // Write speed: --speed-sectors N (sectors per second, as reported by "list") or --speed X (multiple of 1x)
  long sectorsPerSec = 0;
  std::string sps = argVal(argc, argv, L"--speed-sectors");
  std::string sp = argVal(argc, argv, L"--speed");
  if (!sps.empty()) sectorsPerSec = atol(sps.c_str());
  else if (!sp.empty()) {
    double oneX = media >= 17 ? 2195.0 : media >= 4 ? 676.5 : 75.0;  // IMAPI_SECTORS_PER_SECOND_AT_1X_*
    sectorsPerSec = (long)(atof(sp.c_str()) * oneX + 0.5);
  }
  if (sectorsPerSec > 0) {
    try {
      fmt.call(L"SetWriteSpeed", {vI4(sectorsPerSec), vBool(false)});
      long now = (long)fmt.getInt(L"CurrentWriteSpeed");
      char m[160]; sprintf(m, "{\"type\":\"speed\",\"requested\":%ld,\"current\":%ld}", sectorsPerSec, now);
      emit(m);
    } catch (ComError &e) {
      emit("{\"type\":\"log\",\"message\":" + jstr("The burner did not accept the chosen speed; using its default. " + e.msg) + "}");
    }
  } else {
    try { fmt.call(L"SetWriteSpeed", {vI4(0xFFFFFFFF), vBool(false)}); } catch (ComError &) {}  // drive maximum
  }
  try { fmt.put(L"ForceMediaToBeClosed", vBool(true)); } catch (ComError &) {}

  // Keep the app's MCN suppression active across IMAPI's own Write/Verify
  // lifecycle, then open the tray before restoring media notifications.
  WindowsDvdDlDevice completion(rec,nullptr,0,ejectOption(argc,argv));completion.beginFormatBurn();
  IStream *stream = nullptr;
  HRESULT hr = SHCreateStreamOnFileEx(iso, STGM_READ | STGM_SHARE_DENY_WRITE, FILE_ATTRIBUTE_NORMAL, FALSE, nullptr, &stream);
  if (FAILED(hr)) fail(hr, "", "The ISO file could not be opened for reading.");

  Sink *sink = new Sink(FilmDiskBurnEvents, false);
  IConnectionPoint *cp = nullptr;
  DWORD cookie = advise(fmt, sink, &cp);
  setCancelTarget(&fmt);
  CreateThread(nullptr, 0, stdinWatcher, nullptr, 0, nullptr);

  emit("{\"type\":\"progress\",\"phase\":\"initializing\",\"fraction\":0}");
  try {
    completion.markWriting();
    fmt.call(L"Write", {vUnk(stream)});
  } catch (ComError &e) {
    setCancelTarget(nullptr);
    if (cp) { cp->Unadvise(cookie); cp->Release(); }
    sink->Release(); stream->Release();
    if (g_cancelled) fail(0xC0AA0002, "", "Burning was cancelled. The disc is probably unusable.");
    throw;
  }
  setCancelTarget(nullptr);
  if (cp) { cp->Unadvise(cookie); cp->Release(); }
  sink->Release();
  stream->Release();
  completion.finishBurn();
  emit("{\"type\":\"progress\",\"phase\":\"completed\",\"fraction\":1}");
  emit("{\"type\":\"done\",\"ejected\":"+std::string(completion.ejected()?"true":"false")+",\"completionWarning\":"+jstr(completion.ejectWarning())+"}");
  return 0;
}

static int cmdErase(int argc, wchar_t **argv) {
  if (argc < 3) fail(E_INVALIDARG, "", "usage: dfburn erase <burner>");
  emit("{\"type\":\"progress\",\"phase\":\"preparing\",\"fraction\":0}");
  Disp rec = openRecorder(argv[2]);
  Disp er = Disp::create(L"IMAPI2.MsftDiscFormat2Erase");
  er.putRef(L"Recorder", vDisp(rec.p));
  VARIANT cn = vStr(L"FilmDisk by Digital Audit"); er.put(L"ClientName", cn); VariantClear(&cn);
  er.put(L"FullErase", vBool(hasFlag(argc, argv, L"--full")));
  Sink *sink = new Sink(FilmDiskEraseEvents, true);
  IConnectionPoint *cp = nullptr;
  DWORD cookie = advise(er, sink, &cp);
  try { er.call(L"EraseMedia"); }
  catch (ComError &) { if (cp) { cp->Unadvise(cookie); cp->Release(); } sink->Release(); throw; }
  if (cp) { cp->Unadvise(cookie); cp->Release(); }
  sink->Release();
  emit("{\"type\":\"progress\",\"phase\":\"completed\",\"fraction\":1}");
  emit("{\"type\":\"done\"}");
  return 0;
}

int wmain(int argc, wchar_t **argv) {
  InitializeCriticalSection(&g_out);
  HRESULT hr = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
  if (FAILED(hr)) { emit("{\"type\":\"error\",\"message\":\"COM could not be initialised.\"}"); return 2; }
  int rc = 0;
  try {
    if (argc < 2) fail(E_INVALIDARG, "", "usage: dfburn list | eject <burner> | burn <iso> <burner> | erase <burner>");
    if (!wcscmp(argv[1], L"list")) rc = cmdList();
    else if (!wcscmp(argv[1], L"eject")) { if (argc < 3) fail(E_INVALIDARG, "", "usage: dfburn eject <burner>"); Disp rec = openRecorder(argv[2]); rec.call(L"EjectMedia"); emit("{\"type\":\"done\",\"action\":\"eject\"}"); }
    else if (!wcscmp(argv[1], L"burn")) rc = cmdBurn(argc, argv);
    else if (!wcscmp(argv[1], L"erase")) rc = cmdErase(argc, argv);
    else if (!wcscmp(argv[1], L"error-text")) {
      if (argc != 3) fail(E_INVALIDARG, "", "usage: dfburn error-text <hex HRESULT>");
      wchar_t *end = nullptr; unsigned long code = wcstoul(argv[2], &end, 16);
      if (!end || end == argv[2] || *end) fail(E_INVALIDARG, "", "Invalid HRESULT");
      char hex[16]; sprintf(hex, "0x%08lX", code);
      emit("{\"type\":\"error-text\",\"code\":\"" + std::string(hex) + "\",\"message\":" + jstr(hrText((HRESULT)code)) + "}");
    }
    else if (!wcscmp(argv[1], L"verification-option")) {
      const auto level = verificationOption(argc, argv);
      emit("{\"type\":\"verification-option\",\"level\":" + std::to_string((int)level) + "}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-verification-plan")) {
      if((argc!=4&&argc!=6)||(argc==6&&wcscmp(argv[4],L"--verification")))fail(E_INVALIDARG,"","usage: dfburn dvd-dl-verification-plan <sectors> <L0> [--verification none|quick|full]");
      filmdisk::DvdDlPlan plan{dvdNumber(utf8(argv[2])),dvdNumber(utf8(argv[3]))};plan.validate();auto level=verificationOption(argc,argv);
      auto ranges=filmdisk::verificationRanges(plan,(int)level);uint64_t total=0;std::string array="[";
      for(auto r:ranges){if(array.size()>1)array+=",";array+="{\"first\":"+std::to_string(r.first)+",\"end\":"+std::to_string(r.end)+"}";total+=r.end-r.first;}
      array+="]";emit("{\"type\":\"dvd-dl-verification-plan\",\"noDeviceAccess\":true,\"level\":"+std::to_string((int)level)+",\"comparedSectors\":"+std::to_string(total)+",\"ranges\":"+array+"}");
    }
    else if (!wcscmp(argv[1], L"completion-option")) {
      emit("{\"type\":\"completion-option\",\"eject\":"+std::string(ejectOption(argc,argv)?"true":"false")+",\"noDeviceAccess\":true}");
    }
    else if (!wcscmp(argv[1], L"completion-self-test")) {
      emit("{\"type\":\"completion-self-test\",\"passed\":"+std::to_string(filmdisk::runBurnCompletionTests())+"}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-self-test")) {
      auto passed=filmdisk::runDvdDlSelfTests();emit("{\"type\":\"dvd-dl-self-test\",\"passed\":"+std::to_string(passed)+"}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-adapter-self-test")) {
      emit("{\"type\":\"dvd-dl-adapter-self-test\",\"passed\":"+std::to_string(filmdisk::runScsiSafetyTests()+runNativeCancelTests())+",\"noDeviceAccess\":true}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-capabilities")) {
      filmdisk::require(filmdisk::validRecorderClientName(filmdisk::RecorderClientName),"FilmDisk: Ungueltiger interner Name fuer den Laufwerkszugriff.");
      auto engine=Disp::create(L"IMAPI2.MsftWriteEngine2");IWriteEngine2* writer=nullptr;auto hr=engine.p->QueryInterface(__uuidof(IWriteEngine2),(void**)&writer);
      if(FAILED(hr))fail(hr,"DVD-DL Schreibmotor");writer->Release();
      emit("{\"type\":\"dvd-dl-capabilities\",\"protocol\":4,\"verificationModes\":true,\"fixedLayerBreak\":true,\"writeEngine\":true,\"completionEject\":true,\"safetyChecks\":true,\"clientNameValid\":true,\"noDeviceAccess\":true}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-lock-check")) {
      if(argc!=3)fail(E_INVALIDARG,"","usage: dfburn dvd-dl-lock-check <recorder-id|index|drive>");
      auto recorder=openRecorder(argv[2]);acquireDvdRecorderLock(recorder);
      recorder.call(L"ReleaseExclusiveAccess");
      emit("{\"type\":\"dvd-dl-lock-check\",\"acquired\":true,\"released\":true,\"mediaCommandsSent\":false,\"clientName\":"+jstr(filmdisk::RecorderClientName)+"}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-source-check")) {
      if(argc<7)fail(E_INVALIDARG,"","usage: dfburn dvd-dl-source-check <iso> --dvd-l0-sectors N --expected-sha256 HASH");
      auto source=openImageStream(argv[2]);STATSTG info={};auto hr=source->Stat(&info,STATFLAG_NONAME);if(FAILED(hr))fail(hr,"ISO source check");
      auto options=dvdOptions(argc,argv,info.cbSize.QuadPart);if(!options.present||!isDvdImage(source.get()))fail(E_INVALIDARG,"DVD-DL","Kein gueltiger DVD-DL-Master.");
      if(streamSha256(source.get(),info.cbSize.QuadPart)!=options.sha)fail(E_INVALIDARG,"DVD-DL","Die ISO-Pruefsumme weicht vom Master ab.");
      emit("{\"type\":\"dvd-dl-source-check\",\"noDeviceAccess\":true,\"l0Sectors\":"+std::to_string(options.plan.l0)+",\"sha256\":"+jstr(options.sha)+"}");
    }
    else if (!wcscmp(argv[1], L"dvd-dl-inspect")) {
      if(argc!=3)fail(E_INVALIDARG,"","usage: dfburn dvd-dl-inspect <recorder-id|index>");
      auto rec=openRecorder(argv[2]);WindowsDvdDlDevice device(rec);filmdisk::ensureDvdPlusDl(device);
      auto l0=filmdisk::recordedLayer0(device),physical=filmdisk::physicalLayer0(device);
      emit("{\"type\":\"dvd-dl-inspect\",\"readOnly\":true,\"l0Sectors\":"+std::to_string(l0)+",\"physicalL0Sectors\":"+std::to_string(physical)+"}");
    }
    else fail(E_INVALIDARG, "", "unknown command");
  } catch (ComError &e) {
    char code[16]; sprintf(code, "0x%08X", (unsigned)e.hr);
    emit("{\"type\":\"error\",\"code\":\"" + std::string(code) + "\",\"message\":" + jstr(e.msg) + "}");
    rc = 1;
  } catch (const filmdisk::ScsiCommandError& e) {
    char code[16];sprintf(code,"0x%08X",(unsigned)e.result);
    emit("{\"type\":\"error\",\"code\":"+jstr(code)+",\"message\":"+jstr(e.what())+"}");rc=1;
  } catch (const std::exception& e) {
    emit("{\"type\":\"error\",\"code\":\"0x8007000D\",\"message\":"+jstr(e.what())+"}");rc=1;
  }
  CoUninitialize();
  return rc;
}
