#pragma once

#include "Class.g.h"
#include <d2d1_1.h>
#include <dxgi1_3.h>
#include <vector>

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

        // Resize the swap chain and redraw
        void Resize(float width, float height, float scale);

        // Zoom the view by a factor, centered on (x, y) in pixels
        void Zoom(float x, float y, float factor);

        void PanBy(float dx, float dy);

        // Define a simple structure to represent a point in the ink stroke, including its position and pressure.
        struct InkPoint { float x, y, pressure; };
        using Stroke = std::vector<InkPoint>;

        // Add a point to the current stroke, starting a new stroke if necessary
        void AddPoint(float x, float y, float pressure);
        void EndStroke();

        // Render the strokes to the swap chain
        void Render();

    private:
        void CreateDevice();
        void CreateD2DResources();
        void CreateSwapChain();
        void CreateTargetBitmap();

        // Direct3D
        winrt::com_ptr<ID3D11Device> m_device;  // lets C++ talk to GPU
        winrt::com_ptr<ID3D11DeviceContext> m_context;
        winrt::com_ptr<IDXGISwapChain1> m_swapChain; // Swap chain contains the back buffer and front buffer for rendering

        // Direct2D
        winrt::com_ptr<ID2D1Factory1> m_d2dFactory;
        winrt::com_ptr<ID2D1Device> m_d2dDevice;
        winrt::com_ptr<ID2D1DeviceContext> m_d2dContext;
        winrt::com_ptr<ID2D1Bitmap1> m_targetBitmap;
        winrt::com_ptr<ID2D1SolidColorBrush> m_dotBrush;

        // View state
        float m_zoom = 1.0f;
        float m_offsetX = 0.0f;
        float m_offsetY = 0.0f;
        float m_scale = 1.0f;

        // Ink strokes
        std::vector<Stroke> m_strokes;
        winrt::com_ptr<ID2D1SolidColorBrush> m_inkBrush;
        bool m_drawing = false;
        winrt::com_ptr<ID2D1StrokeStyle1> m_roundStyle;
    };
}

namespace winrt::MemoEngine::factory_implementation
{
    struct Class : ClassT<Class, implementation::Class>
    {
    };
}
