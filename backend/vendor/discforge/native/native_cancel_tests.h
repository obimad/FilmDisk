#pragma once
// Calls the production cancellation gate with a local fake IDispatch only.
// No COM activation, recorder enumeration or optical command is possible here.
struct CancelProbe : IDispatch {
  LONG refs=1;int calls=0;
  HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {if(!out)return E_POINTER;*out=nullptr;if(id!=IID_IUnknown&&id!=IID_IDispatch)return E_NOINTERFACE;*out=static_cast<IDispatch*>(this);AddRef();return S_OK;}
  ULONG STDMETHODCALLTYPE AddRef() override {return InterlockedIncrement(&refs);}
  ULONG STDMETHODCALLTYPE Release() override {auto n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
  HRESULT STDMETHODCALLTYPE GetTypeInfoCount(UINT* n) override {if(n)*n=0;return S_OK;}
  HRESULT STDMETHODCALLTYPE GetTypeInfo(UINT,LCID,ITypeInfo**) override {return E_NOTIMPL;}
  HRESULT STDMETHODCALLTYPE GetIDsOfNames(REFIID,LPOLESTR* names,UINT count,LCID,DISPID* ids) override {if(count!=1||wcscmp(names[0],L"CancelWrite"))return DISP_E_UNKNOWNNAME;ids[0]=1;return S_OK;}
  HRESULT STDMETHODCALLTYPE Invoke(DISPID id,REFIID,LCID,WORD,DISPPARAMS*,VARIANT*,EXCEPINFO*,UINT*) override {if(id!=1)return DISP_E_MEMBERNOTFOUND;++calls;return S_OK;}
};
static int runNativeCancelTests() {
  int passed=0;auto test=[&](bool ok){filmdisk::require(ok,"Actual native cancellation gate regression");++passed;};
  auto probe=new CancelProbe();Disp target(probe);g_protectedFinalization=false;setCancelTarget(&target);
  requestCancelWrite();test(probe->calls==1);
  test(beginProtectedFinalization());requestCancelWrite();test(probe->calls==1);
  test(!beginProtectedFinalization());
  setCancelTarget(&target);requestCancelWrite();test(probe->calls==1);
  g_protectedFinalization=false;requestCancelWrite();test(probe->calls==2);
  setCancelTarget(nullptr);requestCancelWrite();test(probe->calls==2);
  return passed;
}
