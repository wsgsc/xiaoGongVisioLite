#include <windows.h>
#include <comdef.h>
#include <cstring>
#include "resource.h"

// These COM type libraries ship with the Windows .NET Framework runtime.
// No C++/CLI toolset or .NET SDK headers/libraries are required.
#pragma warning(push)
#pragma warning(disable: 4192) // Windows SDK already declares these COM interfaces.
#import "mscoree.tlb" raw_interfaces_only named_guids rename_namespace("ClrHosting")
#pragma warning(pop)
#import "mscorlib.tlb" raw_interfaces_only named_guids rename_namespace("Managed") rename("ReportEvent", "InteropServices_ReportEvent") rename("or", "InteropServices_or")

namespace
{
    template<class T> class ComPtr
    {
    public:
        T* value = nullptr;
        ~ComPtr() { if (value) value->Release(); }
        T** address() { return &value; }
        T* operator->() const { return value; }
    };

    class ByteArray
    {
    public:
        SAFEARRAY* value = nullptr;
        ~ByteArray() { if (value) SafeArrayDestroy(value); }

        HRESULT LoadResourceBytes(HINSTANCE instance, int id)
        {
            const auto resource = FindResourceW(instance, MAKEINTRESOURCEW(id), RT_RCDATA);
            if (!resource) return HRESULT_FROM_WIN32(GetLastError());
            const auto size = SizeofResource(instance, resource);
            const auto loaded = LoadResource(instance, resource);
            const auto bytes = loaded ? LockResource(loaded) : nullptr;
            if (!bytes || !size) return E_FAIL;
            value = SafeArrayCreateVector(VT_UI1, 0, size);
            if (!value) return E_OUTOFMEMORY;
            void* destination = nullptr;
            const auto result = SafeArrayAccessData(value, &destination);
            if (FAILED(result)) return result;
            std::memcpy(destination, bytes, size);
            return SafeArrayUnaccessData(value);
        }
    };

    HRESULT RunReader(HINSTANCE instance, int& exitCode)
    {
        // Load the CLR shim from the system directory, never from the working folder.
        const auto shim = LoadLibraryExW(L"mscoree.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!shim) return HRESULT_FROM_WIN32(GetLastError());
        using BindRuntime = HRESULT (STDAPICALLTYPE*)(LPCWSTR, LPCWSTR, DWORD, REFCLSID, REFIID, void**);
        const auto bind = reinterpret_cast<BindRuntime>(GetProcAddress(shim, "CorBindToRuntimeEx"));
        if (!bind) return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
        ComPtr<ClrHosting::ICorRuntimeHost> runtime;
        auto result = bind(L"v4.0.30319", L"wks", 0, __uuidof(ClrHosting::CorRuntimeHost),
                           __uuidof(ClrHosting::ICorRuntimeHost), reinterpret_cast<void**>(runtime.address()));
        if (FAILED(result)) return result;
        result = runtime->Start();
        if (FAILED(result)) return result;
        ComPtr<IUnknown> domainUnknown;
        result = runtime->GetDefaultDomain(domainUnknown.address());
        if (FAILED(result)) return result;
        ComPtr<Managed::_AppDomain> domain;
        result = domainUnknown->QueryInterface(__uuidof(Managed::_AppDomain), reinterpret_cast<void**>(domain.address()));
        if (FAILED(result)) return result;
        ByteArray payload;
        result = payload.LoadResourceBytes(instance, IDR_READER);
        if (FAILED(result)) return result;
        ComPtr<Managed::_Assembly> assembly;
#ifdef _DEBUG
        ByteArray symbols;
        result = symbols.LoadResourceBytes(instance, IDR_READER_SYMBOLS);
        if (FAILED(result)) return result;
        result = domain->Load_4(payload.value, symbols.value, assembly.address());
#else
        result = domain->Load_3(payload.value, assembly.address());
#endif
        if (FAILED(result)) return result;
        ComPtr<Managed::_MethodInfo> entryPoint;
        result = assembly->get_EntryPoint(entryPoint.address());
        if (FAILED(result) || !entryPoint.value) return FAILED(result) ? result : E_UNEXPECTED;
        _variant_t returned;
        result = entryPoint->Invoke_3(_variant_t(), nullptr, &returned);
        if (SUCCEEDED(result)) exitCode = returned.vt == VT_I4 ? returned.lVal : 0;
        return result;
    }
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR, int)
{
    // WPF, clipboard, drag/drop and printing all run on the original STA UI thread.
    const auto apartment = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    int exitCode = 1;
    const auto result = SUCCEEDED(apartment) ? RunReader(instance, exitCode) : apartment;
    if (FAILED(result))
    {
        wchar_t message[1024] = {};
        const _com_error error(result);
        swprintf_s(message, L"无法启动小龚VisioLite（0x%08X）。\n%s\n请确认已安装 .NET Framework 4.8。", static_cast<unsigned>(result), error.ErrorMessage());
        MessageBoxW(nullptr, message, L"小龚VisioLite · 操作未完成", MB_OK | MB_ICONERROR);
    }
    if (SUCCEEDED(apartment)) CoUninitialize();
    return exitCode;
}
