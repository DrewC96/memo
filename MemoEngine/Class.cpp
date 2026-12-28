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
        return L"Hello from MemoEngine!";
    }

    void Class::CreateDevice()
    {
        // Create a D3D11 device
        D3D_FEATURE_LEVEL featureLevel;
        winrt::check_hresult(D3D11CreateDevice(
            nullptr,                                                   // Use default adapter
            D3D_DRIVER_TYPE_HARDWARE,                                  // Use hardware driver
            nullptr,                                                   // No software rasterizer
            D3D11_CREATE_DEVICE_BGRA_SUPPORT,                          // Flags
            nullptr,                                                   // Feature levels (default)
            0,                                                         // Number of feature levels
            D3D11_SDK_VERSION,                                         // SDK version
            m_device.put(),                                            // Output device pointer
            &featureLevel,                                             // Output feature level
            m_context.put()                                            // Output immediate context
        ));
    }

    void Class::CreateSwapChain()
    {
        // Create a DXGI factory
        winrt::com_ptr<IDXGIFactory2> factory;
        winrt::check_hresult(CreateDXGIFactory2(0, IID_PPV_ARGS(factory.put())));
        // Describe the swap chain
        DXGI_SWAP_CHAIN_DESC1 swapChainDesc = {};
        swapChainDesc.Width = 800; // Set the desired width
        swapChainDesc.Height = 600; // Set the desired height
        swapChainDesc.Format = DXGI_FORMAT_B8G8R8A8_UNORM; // Set the desired format
        swapChainDesc.Stereo = FALSE;
        swapChainDesc.SampleDesc.Count = 1; // No multisampling
        swapChainDesc.SampleDesc.Quality = 0;
        swapChainDesc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        swapChainDesc.BufferCount = 2; // Double buffering
        swapChainDesc.Scaling = DXGI_SCALING_STRETCH;
        swapChainDesc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
        swapChainDesc.AlphaMode = DXGI_ALPHA_MODE_IGNORE;
        swapChainDesc.Flags = 0;
        // Create the swap chain
        winrt::check_hresult(factory->CreateSwapChainForComposition(
            m_device.get(),          // The D3D11 device
            &swapChainDesc,         // Swap chain description
            nullptr,                 // Output restrict (optional)
            m_swapChain.put()       // Output swap chain pointer
        ));
    }

    void Class::AttachPanel(winrt::Microsoft::UI::Xaml::Controls::SwapChainPanel const& panel)
    {
        // Create the swap chain if it hasn't been created yet
        if (!m_swapChain)
        {
            CreateDevice();
            CreateSwapChain();
        }
        // Get the native interface for the SwapChainPanel
        auto panelNative = panel.as<ISwapChainPanelNative>();
        // Set the swap chain on the SwapChainPanel
        winrt::check_hresult(panelNative->SetSwapChain(m_swapChain.get()));

        Render(); // Render the first frame
    }

    void Class::Render()
    {
        // Clear the render target to a solid color (e.g., Cornflower Blue)
        winrt::com_ptr<ID3D11Texture2D> backBuffer;
        winrt::check_hresult(m_swapChain->GetBuffer(0, IID_PPV_ARGS(backBuffer.put())));
        winrt::com_ptr<ID3D11RenderTargetView> rtv;
        winrt::check_hresult(m_device->CreateRenderTargetView(backBuffer.get(), nullptr, rtv.put()));
        float clearColor[4] = { 0.392f, 0.584f, 0.929f, 1.0f }; // Cornflower Blue
        m_context->ClearRenderTargetView(rtv.get(), clearColor);
        // Present the swap chain
        winrt::check_hresult(m_swapChain->Present(1, 0));
    }

    void Class::Resize(float width, float height, float scale)
    {
        if (m_swapChain)
        {
            // Resize the swap chain buffers
            winrt::check_hresult(m_swapChain->ResizeBuffers(
                0, // Buffer count (0 means keep the existing count)
                static_cast<UINT>(width * scale), // New width
                static_cast<UINT>(height * scale), // New height
                DXGI_FORMAT_UNKNOWN, // Keep the existing format
                0 // Flags
            ));

            auto swapChain2 = m_swapChain.as<IDXGISwapChain2>();
            DXGI_MATRIX_3X2_F matrix{};

            Render(); // Render after resizing
        }
    }

}
