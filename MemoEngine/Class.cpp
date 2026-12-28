#include "pch.h"
#include "Class.h"
#if __has_include("Class.g.cpp")
#include "Class.g.cpp"
#endif

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace winrt::MemoEngine::implementation
{
    int32_t Class::MyProperty()
    {
        throw hresult_not_implemented();
    }

    void Class::MyProperty(int32_t /* value */)
    {
        throw hresult_not_implemented();
    }

    hstring Class::Hello()
    {
        CreateDevice();
        return L"Hello from MemoEngine!"; 
    }

    void Class::CreateDevice()
    {
        // Create a D3D11 device
        D3D_FEATURE_LEVEL featureLevel;
        HRESULT hr = D3D11CreateDevice(
            nullptr,                                                   // Use default adapter
            D3D_DRIVER_TYPE_HARDWARE,                                  // Use hardware driver
            nullptr,                                                   // No software rasterizer
            D3D11_CREATE_DEVICE_BGRA_SUPPORT,                          // Flags
            nullptr,                                                   // Feature levels (default)
            0,                                                         // Number of feature levels
            D3D11_SDK_VERSION,                                         // SDK version
            m_device.put(),                                            // Output device pointer
            &featureLevel,                                             // Output feature level
            nullptr                                                    // Output immediate context (not needed)
        );

        if (FAILED(hr))
        {
            throw winrt::hresult_error(hr);
        }
    }

}
