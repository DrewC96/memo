#pragma once

#include "Class.g.h"

namespace winrt::MemoEngine::implementation
{
    struct Class : ClassT<Class>
    {
        Class() = default;

        int32_t MyProperty();
        void MyProperty(int32_t value);

        winrt::hstring Hello();

        // SwapChainPanel: the XAML control that displays the swap chain
        void AttachPanel(winrt::Microsoft::UI::Xaml::Controls::SwapChainPanel const& panel);

        // Resize the swap chain and adjust the viewport
        void Resize(float width, float height, float scale);
        
    private:
        // D3D11 device: lets C++ talk to the GPU
        winrt::com_ptr<ID3D11Device> m_device;
        void CreateDevice();

        // Swap chain: manages the buffers that are displayed on the screen
        winrt::com_ptr<IDXGISwapChain1> m_swapChain;
        void CreateSwapChain();

        // D3D11 device context: lets C++ issue rendering commands to the GPU
        winrt::com_ptr<ID3D11DeviceContext> m_context;
        void Render();

    };

}

namespace winrt::MemoEngine::factory_implementation
{
    struct Class : ClassT<Class, implementation::Class>
    {
    };
}
