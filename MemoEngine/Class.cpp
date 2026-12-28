#include "pch.h"
#include "Class.h"
#if __has_include("Class.g.cpp")
#include "Class.g.cpp"
#endif
#include <algorithm>
#include <cmath>

#pragma comment(lib, "d2d1.lib")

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
        D3D_FEATURE_LEVEL featureLevel;
        winrt::check_hresult(D3D11CreateDevice(
            nullptr,                          // Default adapter
            D3D_DRIVER_TYPE_HARDWARE,
            nullptr,                          // No software rasterizer
            D3D11_CREATE_DEVICE_BGRA_SUPPORT, // Required for Direct2D
            nullptr, 0,                       // Default feature levels
            D3D11_SDK_VERSION,
            m_device.put(),
            &featureLevel,
            m_context.put()));
    }

    void Class::CreateD2DResources()
    {
        winrt::check_hresult(D2D1CreateFactory(
            D2D1_FACTORY_TYPE_SINGLE_THREADED, m_d2dFactory.put()));

        auto dxgiDevice = m_device.as<IDXGIDevice>();
        winrt::check_hresult(m_d2dFactory->CreateDevice(
            dxgiDevice.get(), m_d2dDevice.put()));
        winrt::check_hresult(m_d2dDevice->CreateDeviceContext(
            D2D1_DEVICE_CONTEXT_OPTIONS_NONE, m_d2dContext.put()));
        winrt::check_hresult(m_d2dContext->CreateSolidColorBrush(
            D2D1::ColorF(0x30343E), m_dotBrush.put()));
        winrt::check_hresult(m_d2dContext->CreateSolidColorBrush(
            D2D1::ColorF(0xFFFFFF), m_inkBrush.put()));
        winrt::check_hresult(m_d2dFactory->CreateStrokeStyle(
            D2D1::StrokeStyleProperties1(D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND),
            nullptr, 0, m_roundStyle.put()));
    }

    void Class::CreateSwapChain()
    {
        winrt::com_ptr<IDXGIFactory2> factory;
        winrt::check_hresult(CreateDXGIFactory2(0, IID_PPV_ARGS(factory.put())));

        DXGI_SWAP_CHAIN_DESC1 desc = {};
        desc.Width = 800;
        desc.Height = 600;
        desc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.SampleDesc.Count = 1;
        desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        desc.BufferCount = 2;
        desc.Scaling = DXGI_SCALING_STRETCH;
        desc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
        desc.AlphaMode = DXGI_ALPHA_MODE_IGNORE;

        winrt::check_hresult(factory->CreateSwapChainForComposition(
            m_device.get(), &desc, nullptr, m_swapChain.put()));
    }

    void Class::CreateTargetBitmap()
    {
        winrt::com_ptr<IDXGISurface> surface;
        winrt::check_hresult(m_swapChain->GetBuffer(0, IID_PPV_ARGS(surface.put())));

        auto props = D2D1::BitmapProperties1(
            D2D1_BITMAP_OPTIONS_TARGET | D2D1_BITMAP_OPTIONS_CANNOT_DRAW,
            D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE),
            96.0f * m_scale, 96.0f * m_scale);

        winrt::check_hresult(m_d2dContext->CreateBitmapFromDxgiSurface(
            surface.get(), &props, m_targetBitmap.put()));
        m_d2dContext->SetTarget(m_targetBitmap.get());
        m_d2dContext->SetDpi(96.0f * m_scale, 96.0f * m_scale);
    }

    void Class::AttachPanel(winrt::Microsoft::UI::Xaml::Controls::SwapChainPanel const& panel)
    {
        if (!m_swapChain)
        {
            CreateDevice();
            CreateD2DResources();
            CreateSwapChain();
            CreateTargetBitmap();
        }

        auto panelNative = panel.as<ISwapChainPanelNative>();
        winrt::check_hresult(panelNative->SetSwapChain(m_swapChain.get()));

        Render();
    }

    void Class::Render()
    {
        if (!m_targetBitmap) return;

        m_d2dContext->BeginDraw();
        m_d2dContext->Clear(D2D1::ColorF(0x10131A));

        float gap = 32.0f * m_zoom;
        float radius = 1.2f * m_zoom;
        float startX = std::fmod(std::fmod(m_offsetX, gap) + gap, gap);
        float startY = std::fmod(std::fmod(m_offsetY, gap) + gap, gap);
        auto size = m_d2dContext->GetSize();

        for (float x = startX; x < size.width; x += gap)
            for (float y = startY; y < size.height; y += gap)
                m_d2dContext->FillEllipse(
                    D2D1::Ellipse(D2D1::Point2F(x, y), radius, radius),
                    m_dotBrush.get());

        m_d2dContext->SetTransform(
            D2D1::Matrix3x2F::Scale(m_zoom, m_zoom) *
            D2D1::Matrix3x2F::Translation(m_offsetX, m_offsetY));

        for (const auto& stroke : m_strokes)
        {
            if (stroke.size() < 2) continue;
            for (size_t i = 1; i < stroke.size(); ++i)
            {
                const auto& p1 = stroke[i - 1];
                const auto& p2 = stroke[i];
                float pressure = (p1.pressure + p2.pressure) / 2.0f;
                float width = 1.0f + 3.0f * pressure;
                m_d2dContext->DrawLine(
                    D2D1::Point2F(p1.x, p1.y),
                    D2D1::Point2F(p2.x, p2.y),
                    m_inkBrush.get(),
                    width,
                    m_roundStyle.get());
            }
        }

        m_d2dContext->SetTransform(D2D1::Matrix3x2F::Identity());

        winrt::check_hresult(m_d2dContext->EndDraw());
        winrt::check_hresult(m_swapChain->Present(1, 0));
    }

    void Class::Resize(float width, float height, float scale)
    {
        if (!m_swapChain) return;
        m_scale = scale;

        // Release the back buffer before resizing
        m_d2dContext->SetTarget(nullptr);
        m_targetBitmap = nullptr;

        winrt::check_hresult(m_swapChain->ResizeBuffers(
            0,
            (std::max)(static_cast<UINT>(width * scale), 1u),
            (std::max)(static_cast<UINT>(height * scale), 1u),
            DXGI_FORMAT_UNKNOWN, 0));

        DXGI_MATRIX_3X2_F matrix{};
        matrix._11 = 1.0f / scale;
        matrix._22 = 1.0f / scale;
        winrt::check_hresult(
            m_swapChain.as<IDXGISwapChain2>()->SetMatrixTransform(&matrix));

        CreateTargetBitmap();
        Render();
    }

    void Class::Zoom(float x, float y, float factor)
    {
        if (!m_swapChain) return;
        // Adjust the offset to keep the point (x, y) fixed
        float newZoom = std::clamp(m_zoom * factor, 0.25f, 4.0f);
        float ratio = newZoom / m_zoom; // the change actually applied

        m_offsetX = (m_offsetX - x) * ratio + x;
        m_offsetY = (m_offsetY - y) * ratio + y;
        m_zoom = newZoom;
    }

    void Class::PanBy(float dx, float dy)
    {
        if (!m_swapChain) return;
        m_offsetX += dx;
        m_offsetY += dy;
    }

    void Class::AddPoint(float x, float y, float pressure)
    {
        float pageX = (x - m_offsetX) / m_zoom;
        float pageY = (y - m_offsetY) / m_zoom;

        if (!m_drawing)
        {
            m_strokes.emplace_back(); // Start a new stroke
            m_drawing = true;
        }
        m_strokes.back().push_back({ pageX, pageY, pressure });
    }

    void Class::EndStroke()
    {
        m_drawing = false;
    }
}
