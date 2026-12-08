// Included by dfburn.cpp after its COM/output helpers.
#pragma once
#include "dvd_dl_protocol.h"
#include <bcrypt.h>
#include <memory>
#pragma comment(lib,"bcrypt.lib")

static void acquireDvdRecorderLock(const Disp& recorder) {
  filmdisk::require(filmdisk::validRecorderClientName(filmdisk::RecorderClientName),"FilmDisk: Ungueltiger interner Name fuer den Laufwerkszugriff.");
  auto client=vStr(filmdisk::RecorderClientName);
  try {recorder.call(L"AcquireExclusiveAccess",{vBool(false),client});VariantClear(&client);}
  catch(...) {VariantClear(&client);throw;}
}

struct StreamRelease { void operator()(IStream* s) const { if(s)s->Release(); } };
using LockedStream=std::unique_ptr<IStream,StreamRelease>;
static LockedStream openImageStream(const wchar_t* file) {
  IStream* value=nullptr;auto hr=SHCreateStreamOnFileEx(file,STGM_READ|STGM_SHARE_DENY_WRITE,FILE_ATTRIBUTE_NORMAL,FALSE,nullptr,&value);
  if(FAILED(hr))fail(hr,"ISO","Das ISO kann nicht gegen gleichzeitige Aenderungen gesperrt werden.");
  return LockedStream(value);
}
static void seekImage(IStream* stream,uint64_t offset) {
  LARGE_INTEGER pos;pos.QuadPart=offset;auto hr=stream->Seek(pos,STREAM_SEEK_SET,nullptr);if(FAILED(hr))fail(hr,"ISO seek");
}
static std::string streamSha256(IStream* stream,uint64_t size) {
  BCRYPT_ALG_HANDLE alg=nullptr;BCRYPT_HASH_HANDLE hash=nullptr;
  auto check=[](NTSTATUS status){if(status<0)fail(E_FAIL,"SHA256","Die ISO-Pruefsumme konnte nicht berechnet werden.");};
  check(BCryptOpenAlgorithmProvider(&alg,BCRYPT_SHA256_ALGORITHM,nullptr,0));
  std::vector<BYTE> object;
  try {
    DWORD length=0,fetched=0;check(BCryptGetProperty(alg,BCRYPT_OBJECT_LENGTH,(PUCHAR)&length,sizeof(length),&fetched,0));
    object.resize(length);std::vector<BYTE> buffer(1024*1024);BYTE digest[32];
    check(BCryptCreateHash(alg,&hash,object.data(),length,nullptr,0,0));seekImage(stream,0);
    uint64_t total=0,last=0;
    while(total<size) {
      if(g_cancelled)fail(E_IMAPI_REQUEST_CANCELLED,"SHA256");
      ULONG received=0,wanted=(ULONG)std::min(uint64_t(buffer.size()),size-total);auto hr=stream->Read(buffer.data(),wanted,&received);
      if(FAILED(hr)||received!=wanted)fail(E_FAIL,"SHA256","ISO unvollstaendig gelesen.");
      check(BCryptHashData(hash,buffer.data(),received,0));total+=received;
      auto now=GetTickCount64();if(now-last>=250||total==size){last=now;emit("{\"type\":\"progress\",\"phase\":\"hashing\",\"fraction\":"+std::to_string(double(total)/size)+"}");}
    }
    check(BCryptFinishHash(hash,digest,32,0));std::string value;char hex[3];
    for(auto byte:digest){sprintf(hex,"%02x",byte);value+=hex;}
    BCryptDestroyHash(hash);hash=nullptr;BCryptCloseAlgorithmProvider(alg,0);alg=nullptr;seekImage(stream,0);return value;
  }catch(...){if(hash)BCryptDestroyHash(hash);if(alg)BCryptCloseAlgorithmProvider(alg,0);throw;}
}
static bool isDvdImage(IStream* stream) {
  std::vector<char> header(65536);ULONG got=0;seekImage(stream,0);auto hr=stream->Read(header.data(),(ULONG)header.size(),&got);seekImage(stream,0);
  if(FAILED(hr))fail(hr,"DVD header");std::string bytes(header.data(),got);
  for(size_t sector=16;sector<32;++sector) {
    auto at=sector*2048;if(at+7<=bytes.size()&&bytes[at]==0&&bytes.compare(at+1,5,"NSR02")==0)return true;
  }
  return false;
}
struct DvdEngineSink : Sink {
  DvdEngineSink():Sink(__uuidof(DWriteEngine2Events),false){}
  HRESULT STDMETHODCALLTYPE Invoke(DISPID id,REFIID,LCID,WORD,DISPPARAMS* dp,VARIANT*,EXCEPINFO*,UINT*) override {
    if(id!=0x100||!dp||dp->cArgs<2)return S_OK;
    try {
      auto& v=dp->rgvarg[0];if(v.vt!=VT_DISPATCH||!v.pdispVal)return S_OK;v.pdispVal->AddRef();Disp a(v.pdispVal);
      auto count=a.getInt(L"SectorCount"),done=a.getInt(L"LastWrittenLba")-a.getInt(L"StartLba")+1;
      done=std::max(0LL,std::min(count,done));auto elapsed=(GetTickCount()-start)/1000;
      emit("{\"type\":\"progress\",\"phase\":\"writing\",\"fraction\":"+std::to_string(count>0?double(done)/count:0)+",\"bytesDone\":"+std::to_string(done*2048)+",\"elapsed\":"+std::to_string(elapsed)+"}");
    }catch(const ComError&){}return S_OK;
  }
};
class WindowsDvdDlDevice : public filmdisk::DvdDlDevice {
  Disp recorder;IDiscRecorder2Ex* ex=nullptr;IStream* image=nullptr;
  bool writable=false,locked=false,mcn=false,prevented=false;ULONGLONG lastProgress=0;LONG sectorRate=0;
  void check(HRESULT hr,const BYTE* sense,const char* stage) {
    auto key=sense[2]&15;
    if(FAILED(hr)||key>1) {
      char detail[100];sprintf(detail," · Sense %02X/%02X/%02X",key,sense[12],sense[13]);
      fail(FAILED(hr)?hr:E_FAIL,stage,hrText(FAILED(hr)?hr:E_FAIL)+detail);
    }
  }
public:
  WindowsDvdDlDevice(const Disp& rec,IStream* stream=nullptr,LONG sectorsPerSecond=0):recorder(rec),image(stream),writable(stream!=nullptr),sectorRate(sectorsPerSecond) {
    auto hr=recorder.p->QueryInterface(__uuidof(IDiscRecorder2Ex),(void**)&ex);if(FAILED(hr))fail(hr,"DVD-DL recorder");
  }
  ~WindowsDvdDlDevice() {
    if(prevented){try{noData({0x1e,0,0,0,0,0},15);}catch(...){}}
    if(mcn){try{recorder.call(L"EnableMcn");}catch(...){}}
    if(locked){try{recorder.call(L"ReleaseExclusiveAccess");}catch(...){}}
    if(ex)ex->Release();if(locked)SetThreadExecutionState(ES_CONTINUOUS);
  }
  void beginBurn() {
    filmdisk::require(writable,"Read-only inspection cannot start a burn.");
    acquireDvdRecorderLock(recorder);locked=true;
    SetThreadExecutionState(ES_CONTINUOUS|ES_SYSTEM_REQUIRED);
    recorder.call(L"DisableMcn");mcn=true;noData({0x1e,0,0,0,1,0},15);prevented=true;
  }
  filmdisk::Bytes get(const filmdisk::Bytes& command,uint32_t bytes,uint32_t timeout=15) override {
    filmdisk::require(command[0]==0xad||command[0]==0x46||command[0]==0x51||command[0]==0x52||command[0]==0x25||command[0]==0x28,"DVD-DL: Kein erlaubter Lesebefehl.");
    auto cdb=command;filmdisk::Bytes output(bytes);BYTE sense[18]={};ULONG got=0;
    auto hr=ex->SendCommandGetDataFromDevice(cdb.data(),(ULONG)cdb.size(),sense,timeout,output.data(),bytes,&got);
    check(hr,sense,"DVD-DL lesen");filmdisk::require(got==bytes,"DVD-DL: Unvollstaendiger Lesezugriff vom Brenner.");return output;
  }
  void send(const filmdisk::Bytes& command,const filmdisk::Bytes& data,uint32_t timeout) override {
    filmdisk::require(writable&&locked,"DVD-DL: Kein exklusiver Brennauftrag.");
    filmdisk::require(command[0]==0xbf||command[0]==0xb6,"DVD-DL: Unerwarteter Sendebefehl.");
    auto cdb=command,buffer=data;BYTE sense[18]={};auto hr=ex->SendCommandSendDataToDevice(cdb.data(),(ULONG)cdb.size(),sense,timeout,buffer.data(),(ULONG)buffer.size());
    check(hr,sense,"DVD-DL Einstellungen setzen");
  }
  void noData(const filmdisk::Bytes& command,uint32_t timeout) override {
    filmdisk::require(writable&&locked,"DVD-DL: Kein exklusiver Brennauftrag.");
    filmdisk::require(command[0]==0x35||command[0]==0x5b||command[0]==0x1e,"DVD-DL: Unerwarteter Abschlussbefehl.");
    auto cdb=command;BYTE sense[18]={};auto hr=ex->SendCommandNoData(cdb.data(),(ULONG)cdb.size(),sense,timeout);check(hr,sense,"DVD-DL abschliessen");
  }
  void waitReady() override {
    auto deadline=GetTickCount64()+600000;
    while(true) {
      cancelCheck();BYTE cdb[6]={},sense[18]={};auto hr=ex->SendCommandNoData(cdb,6,sense,15);
      if(SUCCEEDED(hr)&&(sense[2]&15)<=1)return;
      auto key=sense[2]&15;bool waiting=(key==2&&sense[12]==4)||(key==6&&(sense[12]==0x28||sense[12]==0x29));
      if(!waiting)check(hr,sense,"DVD-DL Abschluss bestaetigen");
      if(GetTickCount64()>=deadline)fail(E_IMAPI_RECORDER_COMMAND_TIMEOUT,"DVD-DL abschliessen","Der Brenner bestaetigt den Disc-Abschluss nicht. Keine Freigabe.");
      progress("finalizing");Sleep(250);
    }
  }
  void cancelCheck() override {if(g_cancelled)fail(E_IMAPI_REQUEST_CANCELLED,"DVD-DL","Brennen abgebrochen. Der Rohling ist nicht zur Verwendung freigegeben.");}
  void progress(const char* phase,uint64_t done=0,uint64_t total=0) override {
    auto now=GetTickCount64();if(total&&done!=total&&now-lastProgress<250)return;lastProgress=now;
    emit("{\"type\":\"progress\",\"phase\":"+jstr(phase)+",\"fraction\":"+std::to_string(total?double(done)/total:0)+",\"bytesRead\":"+std::to_string(done*2048)+",\"bytesToVerify\":"+std::to_string(total*2048)+"}");
  }
  void writeImage(const filmdisk::DvdDlPlan& plan) override {
    filmdisk::require(writable&&locked,"DVD-DL: Kein exklusiver Brennauftrag.");cancelCheck();seekImage(image,0);
    Disp engine=Disp::create(L"IMAPI2.MsftWriteEngine2");IWriteEngine2* writer=nullptr;
    auto hr=engine.p->QueryInterface(__uuidof(IWriteEngine2),(void**)&writer);if(FAILED(hr))fail(hr,"DVD-DL Schreibmotor");
    struct ReleaseWriter {IWriteEngine2* p;~ReleaseWriter(){p->Release();}} release{writer};
    hr=writer->put_Recorder(ex);if(FAILED(hr))fail(hr,"DVD-DL Recorder");
    hr=writer->put_BytesPerSector(2048);if(FAILED(hr))fail(hr,"DVD-DL Sektorformat");
    hr=writer->put_UseStreamingWrite12(VARIANT_FALSE);if(FAILED(hr))fail(hr,"DVD-DL Schreibmodus");
    hr=writer->put_StartingSectorsPerSecond(sectorRate);if(FAILED(hr))fail(hr,"DVD-DL Schreibtempo");
    hr=writer->put_EndingSectorsPerSecond(sectorRate);if(FAILED(hr))fail(hr,"DVD-DL Schreibtempo");
    auto sink=new DvdEngineSink();IConnectionPoint* point=nullptr;auto cookie=advise(engine,sink,&point);
    if(!point){sink->Release();fail(E_FAIL,"DVD-DL Fortschritt","Der Schreibmotor liefert keinen Schreibfortschritt. Kein Schreibstart.");}
    setCancelTarget(&engine);
    try {cancelCheck();hr=writer->WriteSection(image,0,(LONG)plan.sectors);if(FAILED(hr))fail(hr,"DVD-DL Daten schreiben");}
    catch(...){setCancelTarget(nullptr);point->Unadvise(cookie);point->Release();sink->Release();throw;}
    setCancelTarget(nullptr);point->Unadvise(cookie);point->Release();sink->Release();
  }
  void compare(uint32_t lba,uint32_t sectors) override {
    filmdisk::Bytes cdb(10);cdb[0]=0x28;filmdisk::put32(cdb,2,lba);cdb[7]=uint8_t(sectors>>8);cdb[8]=uint8_t(sectors);
    filmdisk::Bytes data;
    try{data=get(cdb,sectors*2048,15);}catch(const ComError& e){fail(e.hr,"LBA "+std::to_string(lba),e.msg);}
    filmdisk::Bytes reference(data.size());seekImage(image,uint64_t(lba)*2048);ULONG got=0;
    auto hr=image->Read(reference.data(),(ULONG)reference.size(),&got);if(FAILED(hr))fail(hr,"ISO vergleichen");
    if(got!=data.size()||reference!=data)fail(E_IMAPI_BURN_VERIFICATION_FAILED,"LBA "+std::to_string(lba),"Die gelesenen DVD-Daten stimmen nicht mit dem Master ueberein. Disc nicht verwenden.");
  }
};
