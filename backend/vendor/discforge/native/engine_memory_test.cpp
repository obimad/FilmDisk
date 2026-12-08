#define wmain unusedFilmDiskMain
#include "dfburn.cpp"
#undef wmain
#include <atomic>
#include <thread>

struct MemoryRecorder : IDiscRecorder2Ex {
  LONG refs=1;ULONG limit=65536;uint32_t boundary=1635648;int writes=0,crossings=0,unexpected=0;
  uint32_t nextLba=1635136,totalBlocks=1636160;uint64_t receivedBytes=0;int gaps=0;
  BCRYPT_ALG_HANDLE algorithm=nullptr;BCRYPT_HASH_HANDLE hash=nullptr;std::vector<BYTE> hashObject;
  MemoryRecorder(){DWORD size=0,got=0;if(BCryptOpenAlgorithmProvider(&algorithm,BCRYPT_SHA256_ALGORITHM,nullptr,0)<0)fail(E_FAIL,"hash init");BCryptGetProperty(algorithm,BCRYPT_OBJECT_LENGTH,(PUCHAR)&size,4,&got,0);hashObject.resize(size);if(BCryptCreateHash(algorithm,&hash,hashObject.data(),size,nullptr,0,0)<0)fail(E_FAIL,"hash init");}
  ~MemoryRecorder(){if(hash)BCryptDestroyHash(hash);if(algorithm)BCryptCloseAlgorithmProvider(algorithm,0);}
  std::string digest(){BYTE value[32];if(BCryptFinishHash(hash,value,32,0)<0)fail(E_FAIL,"hash finish");std::string result;char hex[3];for(auto b:value){sprintf(hex,"%02x",b);result+=hex;}return result;}
  HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {if(!out)return E_POINTER;*out=nullptr;if(id==IID_IUnknown||id==__uuidof(IDiscRecorder2Ex)){*out=static_cast<IDiscRecorder2Ex*>(this);AddRef();return S_OK;}return E_NOINTERFACE;}
  ULONG STDMETHODCALLTYPE AddRef() override {return InterlockedIncrement(&refs);}
  ULONG STDMETHODCALLTYPE Release() override {auto n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
  HRESULT unused(const char* method){++unexpected;emit("{\"type\":\"unexpected\",\"method\":"+jstr(method)+"}");return E_NOTIMPL;}
  HRESULT STDMETHODCALLTYPE SendCommandNoData(BYTE* c,ULONG n,BYTE* sense,ULONG) override {ZeroMemory(sense,18);emit("{\"type\":\"no-data\",\"opcode\":"+std::to_string(c[0])+"}");return unused("SendCommandNoData");}
  HRESULT STDMETHODCALLTYPE SendCommandSendDataToDevice(BYTE* c,ULONG n,BYTE* sense,ULONG,BYTE* buffer,ULONG size) override {
    ZeroMemory(sense,18);if(c[0]!=0x2a&&c[0]!=0xaa)return unused("non-WRITE data command");
    uint32_t lba=(uint32_t(c[2])<<24)|(uint32_t(c[3])<<16)|(uint32_t(c[4])<<8)|c[5];
    uint32_t count=c[0]==0x2a?((uint32_t(c[7])<<8)|c[8]):((uint32_t(c[6])<<24)|(uint32_t(c[7])<<16)|(uint32_t(c[8])<<8)|c[9]);
    ++writes;if(lba<boundary&&uint64_t(lba)+count>boundary)++crossings;
    if(lba!=nextLba||uint64_t(count)*2048!=size||size>limit)++gaps;
    nextLba=lba+count;receivedBytes+=size;if(BCryptHashData(hash,buffer,size,0)<0)return E_FAIL;
    if(writes<=3||(lba+256>=boundary&&lba<=boundary+256)||lba+256>=totalBlocks)
      emit("{\"type\":\"memory-write\",\"opcode\":"+std::to_string(c[0])+",\"lba\":"+std::to_string(lba)+",\"blocks\":"+std::to_string(count)+",\"bytes\":"+std::to_string(size)+",\"flags\":"+std::to_string(c[1])+"}");return S_OK;
  }
  HRESULT STDMETHODCALLTYPE SendCommandGetDataFromDevice(BYTE* c,ULONG n,BYTE* sense,ULONG,BYTE* buffer,ULONG size,ULONG* fetched) override {
    ZeroMemory(sense,18);ZeroMemory(buffer,size);*fetched=size;
    if(c[0]==0x5c&&size>=12){filmdisk::Bytes b(12);b[1]=10;filmdisk::put32(b,4,4*1024*1024);filmdisk::put32(b,8,4*1024*1024);memcpy(buffer,b.data(),12);return S_OK;}
    return unused(("read opcode "+std::to_string(c[0])).c_str());
  }
  HRESULT STDMETHODCALLTYPE ReadDvdStructure(ULONG,ULONG,ULONG,ULONG,BYTE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("ReadDvdStructure");}
  HRESULT STDMETHODCALLTYPE SendDvdStructure(ULONG,BYTE*,ULONG) override {return unused("SendDvdStructure");}
  HRESULT STDMETHODCALLTYPE GetAdapterDescriptor(BYTE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetAdapterDescriptor");}
  HRESULT STDMETHODCALLTYPE GetDeviceDescriptor(BYTE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetDeviceDescriptor");}
  HRESULT STDMETHODCALLTYPE GetDiscInformation(BYTE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetDiscInformation");}
  HRESULT STDMETHODCALLTYPE GetTrackInformation(ULONG,IMAPI_READ_TRACK_ADDRESS_TYPE,BYTE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetTrackInformation");}
  HRESULT STDMETHODCALLTYPE GetFeaturePage(IMAPI_FEATURE_PAGE_TYPE feature,BOOLEAN current,BYTE** p,ULONG* n) override {
    emit("{\"type\":\"feature-request\",\"feature\":"+std::to_string((int)feature)+",\"currentOnly\":"+(current?std::string("true"):"false")+"}");
    *p=nullptr;*n=0;
    if(feature==0x107){const BYTE fixture[]={1,7,0x15,4,0x1f,0,0,0};*p=(BYTE*)CoTaskMemAlloc(8);if(!*p)return E_OUTOFMEMORY;memcpy(*p,fixture,8);*n=8;return S_OK;}
    return unused("GetFeaturePage");}
  HRESULT STDMETHODCALLTYPE GetModePage(IMAPI_MODE_PAGE_TYPE,IMAPI_MODE_PAGE_REQUEST_TYPE,BYTE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetModePage");}
  HRESULT STDMETHODCALLTYPE SetModePage(IMAPI_MODE_PAGE_REQUEST_TYPE,BYTE*,ULONG) override {return unused("SetModePage");}
  HRESULT STDMETHODCALLTYPE GetSupportedFeaturePages(BOOLEAN,IMAPI_FEATURE_PAGE_TYPE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetSupportedFeaturePages");}
  HRESULT STDMETHODCALLTYPE GetSupportedProfiles(BOOLEAN,IMAPI_PROFILE_TYPE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetSupportedProfiles");}
  HRESULT STDMETHODCALLTYPE GetSupportedModePages(IMAPI_MODE_PAGE_REQUEST_TYPE,IMAPI_MODE_PAGE_TYPE** p,ULONG* n) override {*p=nullptr;*n=0;return unused("GetSupportedModePages");}
  HRESULT STDMETHODCALLTYPE GetByteAlignmentMask(ULONG* n) override {*n=0;return S_OK;}
  HRESULT STDMETHODCALLTYPE GetMaximumNonPageAlignedTransferSize(ULONG* n) override {*n=limit;return S_OK;}
  HRESULT STDMETHODCALLTYPE GetMaximumPageAlignedTransferSize(ULONG* n) override {*n=limit;return S_OK;}
};

// Device-free: no physical recorder is constructed, enumerated or forwarded to.
static int runProbe(int argc,wchar_t** argv) {
  filmdisk::require(argc==4,"Usage: engine-memory-test <ISO> <L0 sectors> <expected SHA256>");
  auto stream=openImageStream(argv[1]);STATSTG stat={};if(FAILED(stream->Stat(&stat,STATFLAG_NONAME)))fail(E_FAIL,"ISO stat");
  filmdisk::DvdDlPlan plan{uint32_t(stat.cbSize.QuadPart/2048),uint32_t(_wtoi(argv[2]))};plan.validate();
  filmdisk::require(stat.cbSize.QuadPart==uint64_t(plan.sectors)*2048,"Invalid image size");
  std::string expected=utf8(argv[3]);filmdisk::require(expected.size()==64,"Expected SHA256 required");
  auto target=new MemoryRecorder();target->nextLba=0;target->totalBlocks=plan.sectors;target->boundary=plan.l0;
  auto engine=Disp::create(L"IMAPI2.MsftWriteEngine2");IWriteEngine2* writer=nullptr;
  auto hr=engine.p->QueryInterface(__uuidof(IWriteEngine2),(void**)&writer);if(FAILED(hr))fail(hr,"writer");
  auto checked=[](HRESULT h){if(FAILED(h))fail(h,"Engine test setup");};
  checked(writer->put_Recorder(target));checked(writer->put_BytesPerSector(2048));checked(writer->put_UseStreamingWrite12(VARIANT_FALSE));
  checked(writer->put_StartingSectorsPerSecond(2705));checked(writer->put_EndingSectorsPerSecond(2705));
  auto start=GetTickCount64();hr=writer->WriteSection(stream.get(),0,(LONG)plan.sectors);writer->Release();
  auto digest=target->digest();bool valid=SUCCEEDED(hr)&&digest==expected&&!target->gaps&&!target->crossings&&!target->unexpected&&target->receivedBytes==stat.cbSize.QuadPart&&target->nextLba==plan.sectors;
  emit("{\"type\":\"memory-result\",\"physicalDeviceAccess\":false,\"passed\":"+std::string(valid?"true":"false")+",\"writes\":"+std::to_string(target->writes)+",\"receivedBytes\":"+std::to_string(target->receivedBytes)+",\"gapsOrSizeErrors\":"+std::to_string(target->gaps)+",\"crossBoundaryCommands\":"+std::to_string(target->crossings)+",\"sha256\":"+jstr(digest)+",\"elapsedMs\":"+std::to_string(GetTickCount64()-start)+"}");
  target->Release();return valid?0:1;
}
int wmain(int argc,wchar_t** argv){InitializeCriticalSection(&g_out);auto hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(hr))return 2;int rc=0;try{rc=runProbe(argc,argv);}catch(const ComError& e){emit("{\"type\":\"error\",\"message\":"+jstr(e.msg)+"}");rc=1;}catch(const std::exception& e){emit("{\"type\":\"error\",\"message\":"+jstr(e.what())+"}");rc=1;}CoUninitialize();return rc;}
