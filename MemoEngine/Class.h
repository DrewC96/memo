#pragma once

#include "Class.g.h"
#include <d2d1_1.h>
#include <dxgi1_3.h>
#include <vector>
#include <unordered_map>
#include <winsqlite/winsqlite3.h>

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
        struct InkPoint { float x, y, pressure; uint32_t time{ 0 }; }; // ms since the stroke began
        struct Stroke
        {
            uint32_t color;
            bool highlighter;
            std::vector<InkPoint> points;
            bool selected{ false };      // UI only, not saved

            winrt::guid id{};            // set once, never changes
            int64_t created{ 0 };        // ms since 1970, UTC
            int64_t modified{ 0 };       // updated on move, recolor or delete
            bool deleted{ false };
        };

        // Add a point to the current stroke, starting a new stroke if necessary
        void AddPoint(float x, float y, float pressure, uint64_t timestamp);
        void EndStroke();
        void SetPage(winrt::hstring const& pageId);

        // Lasso selection
        void LassoPoint(float x, float y);
        void LassoEnd();
        void DeleteSelected();
        Windows::Foundation::Rect SelectionBounds();
        void ClearSelection();

        // Erase strokes near the given point (x, y) in pixels
        void EraseAt(float x, float y);
        
        // Set the color of the pen for subsequent strokes
        void SetPen(uint32_t color, bool highlighter);

        // Render the strokes to the swap chain
        void Render();

        void OpenNotebook(winrt::hstring const& path);
        void CloseNotebook();
        void SavePage(winrt::hstring const& pageId);

        winrt::com_array<uint8_t> GetPageData(winrt::hstring const& pageId);
        void SetPageData(winrt::hstring const& pageId, winrt::array_view<uint8_t const> data);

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
        std::unordered_map<winrt::hstring, std::vector<Stroke>> m_pages;
        winrt::hstring m_currentPage;
        winrt::com_ptr<ID2D1SolidColorBrush> m_inkBrush;
        bool m_drawing = false;
        uint64_t m_strokeStart{ 0 };
        winrt::com_ptr<ID2D1StrokeStyle1> m_roundStyle;
        uint32_t m_penColor{ 0xFFFFFF };
        bool m_highlighter{ false };

        // Lasso selection
        std::vector<D2D1_POINT_2F> m_lasso;
        bool m_moving{ false };
        D2D1_POINT_2F m_lastMove{};
        bool InSelection(float x, float y);

        // Database handler for SQLite
        sqlite3* m_db{ nullptr };

        void LoadPage(winrt::hstring const& pageId);
    };
}

namespace winrt::MemoEngine::factory_implementation
{
    struct Class : ClassT<Class, implementation::Class>
    {
    };
}
