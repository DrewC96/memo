#include "pch.h"
#include "Class.h"
#if __has_include("Class.g.cpp")
#include "Class.g.cpp"
#endif
#include <algorithm>
#include <cmath>
#include <chrono>
#include <cstring>
#include <type_traits>

#pragma comment(lib, "d2d1.lib")
#pragma comment(lib, "winsqlite3.lib")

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

    static bool PointInPolygon(float x, float y, std::vector<D2D1_POINT_2F> const& poly)
    {
        bool inside = false;
        for (size_t i = 0, j = poly.size() - 1; i < poly.size(); j = i++)
        {
            auto a = poly[i], b = poly[j];
            if ((a.y > y) != (b.y > y) &&
                x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }

    static int64_t NowMs()
    {
        using namespace std::chrono;
        return duration_cast<milliseconds>(system_clock::now().time_since_epoch()).count();
    }

    template <typename T>
    static void Put(std::vector<uint8_t>& out, T const& value)
    {
        static_assert(std::is_trivially_copyable_v<T>);
        auto p = reinterpret_cast<uint8_t const*>(&value);
        out.insert(out.end(), p, p + sizeof(T));
    }

    template <typename T>
    static T Get(std::vector<uint8_t> const& in, size_t& pos)
    {
        static_assert(std::is_trivially_copyable_v<T>);
        if (sizeof(T) > in.size() - pos)
            throw winrt::hresult_error(E_FAIL, L"Page data is truncated");

        T value;
        std::memcpy(&value, in.data() + pos, sizeof(T));
        pos += sizeof(T);
        return value;
    }

    static constexpr uint32_t PageVersion = 1;

    static std::vector<uint8_t> Serialize(std::vector<Class::Stroke> const& strokes)
    {
        std::vector<uint8_t> out;
        Put(out, PageVersion);
        Put(out, static_cast<uint32_t>(strokes.size()));

        for (auto const& s : strokes)
        {
            Put(out, s.id);
            Put(out, s.color);
            Put(out, static_cast<uint8_t>(s.highlighter));
            Put(out, s.created);
            Put(out, s.modified);
            Put(out, static_cast<uint8_t>(s.deleted));
            Put(out, static_cast<uint32_t>(s.points.size()));

            auto p = reinterpret_cast<uint8_t const*>(s.points.data());
            out.insert(out.end(), p, p + s.points.size() * sizeof(Class::InkPoint));
        }
        return out;
    }

    static std::vector<Class::Stroke> Deserialize(std::vector<uint8_t> const& bytes)
    {
        size_t pos = 0;
        if (Get<uint32_t>(bytes, pos) != PageVersion)
            throw winrt::hresult_error(E_FAIL, L"Unknown page version");

        auto strokeCount = Get<uint32_t>(bytes, pos);
        std::vector<Class::Stroke> strokes;

        for (uint32_t i = 0; i < strokeCount; ++i)
        {
            Class::Stroke s{};
            s.id = Get<winrt::guid>(bytes, pos);
            s.color = Get<uint32_t>(bytes, pos);
            s.highlighter = Get<uint8_t>(bytes, pos) != 0;
            s.created = Get<int64_t>(bytes, pos);
            s.modified = Get<int64_t>(bytes, pos);
            s.deleted = Get<uint8_t>(bytes, pos) != 0;

            auto pointCount = Get<uint32_t>(bytes, pos);
            if (pointCount > (bytes.size() - pos) / sizeof(Class::InkPoint))
                throw winrt::hresult_error(E_FAIL, L"Page data is truncated");

            s.points.resize(pointCount);
            size_t size = pointCount * sizeof(Class::InkPoint);
            if (size > 0)
                std::memcpy(s.points.data(), bytes.data() + pos, size);
            pos += size;

            strokes.push_back(std::move(s));
        }
        return strokes;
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

        for (const auto& stroke : m_pages[m_currentPage])
        {
            if (stroke.deleted || stroke.points.size() < 2) continue;


            if (stroke.selected)
            {
                m_inkBrush->SetColor(D2D1::ColorF(0x6A8E72));
                float extra = stroke.highlighter ? 24.0f : 8.0f;
                for (size_t i = 1; i < stroke.points.size(); ++i)
                    m_d2dContext->DrawLine(
                        D2D1::Point2F(stroke.points[i - 1].x, stroke.points[i - 1].y),
                        D2D1::Point2F(stroke.points[i].x, stroke.points[i].y),
                        m_inkBrush.get(), extra, m_roundStyle.get());
            }

            m_inkBrush->SetColor(D2D1::ColorF(stroke.color));

            if (stroke.highlighter)
                m_d2dContext->PushLayer(D2D1::LayerParameters1(
                    D2D1::InfiniteRect(), nullptr, D2D1_ANTIALIAS_MODE_PER_PRIMITIVE,
                    D2D1::IdentityMatrix(), 0.4f), nullptr);

            for (size_t i = 1; i < stroke.points.size(); ++i)
            {
                const auto& p1 = stroke.points[i - 1];
                const auto& p2 = stroke.points[i];
                float pressure = (p1.pressure + p2.pressure) / 2.0f;
                float width = stroke.highlighter ? 18.0f : 1.0f + 3.0f * pressure;
                m_d2dContext->DrawLine(
                    D2D1::Point2F(p1.x, p1.y),
                    D2D1::Point2F(p2.x, p2.y),
                    m_inkBrush.get(),
                    width,
                    m_roundStyle.get());
            }

            if (stroke.highlighter) m_d2dContext->PopLayer();
        }

        m_inkBrush->SetColor(D2D1::ColorF(0x8A8A90));
        for (size_t i = 1; i < m_lasso.size(); ++i)
            m_d2dContext->DrawLine(m_lasso[i - 1], m_lasso[i], m_inkBrush.get(), 1.0f / m_zoom);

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

    void Class::AddPoint(float x, float y, float pressure, uint64_t timestamp)
    {
        float pageX = (x - m_offsetX) / m_zoom;
        float pageY = (y - m_offsetY) / m_zoom;

        auto& strokes = m_pages[m_currentPage];
        if (!m_drawing)
        {
            Stroke stroke{ m_penColor, m_highlighter,{} };
            stroke.id = winrt::Windows::Foundation::GuidHelper::CreateNewGuid();
            stroke.created = stroke.modified = NowMs();
            strokes.push_back(std::move(stroke));
            m_strokeStart = timestamp;
            m_drawing = true;
        }
        uint32_t time = static_cast<uint32_t>((timestamp - m_strokeStart) / 1000);
        strokes.back().points.push_back({ pageX, pageY, pressure, time });
    }

    void Class::EndStroke()
    {
        m_drawing = false;
    }

    void Class::EraseAt(float x, float y)
    {
        float pageX = (x - m_offsetX) / m_zoom;
        float pageY = (y - m_offsetY) / m_zoom;
        float eraseRadius = 10.0f / m_zoom;
        for (auto& stroke : m_pages[m_currentPage])
        {
            if (stroke.deleted) continue;

            for (const auto& point : stroke.points)
            {
                float dx = point.x - pageX;
                float dy = point.y - pageY;
                if (dx * dx + dy * dy <= eraseRadius * eraseRadius)
                {
                    stroke.deleted = true;
                    stroke.selected = false;
                    stroke.modified = NowMs();
                    break;
                }
            }
        }
    }

    bool Class::InSelection(float x, float y)
    {
        float left = FLT_MAX, top = FLT_MAX;
        float right = -FLT_MAX, bottom = -FLT_MAX;

        for (const auto& stroke : m_pages[m_currentPage])
        {
            if (!stroke.selected) continue;
            for (const auto& p : stroke.points)
            {
                left = (std::min)(left, p.x);
                right = (std::max)(right, p.x);
                top = (std::min)(top, p.y);
                bottom = (std::max)(bottom, p.y);
            }
        }
        return x >= left && x <= right && y >= top && y <= bottom;
    }

    void Class::LassoPoint(float x, float y)
    {
        float pageX = (x - m_offsetX) / m_zoom;
        float pageY = (y - m_offsetY) / m_zoom;

        if (!m_moving && m_lasso.empty() && InSelection(pageX, pageY))
        {
            m_moving = true;
            m_lastMove = { pageX, pageY };
            return;
        }
        if (m_moving)
        {
            float dx = pageX - m_lastMove.x, dy = pageY - m_lastMove.y;
            for (auto& stroke : m_pages[m_currentPage])
            {
                if (stroke.selected)
                {
                    if (dx != 0 || dy != 0) stroke.modified = NowMs();
                    for (auto& point : stroke.points) { point.x += dx; point.y += dy; }
                }
            }
            m_lastMove = { pageX, pageY };
            return;
        }

        m_lasso.push_back(D2D1::Point2F(pageX, pageY));
    }

    void Class::LassoEnd()
    {
        if (m_moving) { m_moving = false; return; }

        if (m_lasso.size() < 3)
        {
            for (auto& stroke : m_pages[m_currentPage]) stroke.selected = false;
            m_lasso.clear();
            return;
        }
        auto& strokes = m_pages[m_currentPage];
        for (auto& stroke : strokes)
        {
            size_t count = 0;
            for (const auto& point : stroke.points)
            {
                if (PointInPolygon(point.x, point.y, m_lasso))
                    ++count;
            }
            stroke.selected = !stroke.deleted && count * 2 > stroke.points.size(); // more than half
        }
        m_lasso.clear();
    }

    void Class::DeleteSelected()
    {
        auto& strokes = m_pages[m_currentPage];
        for (auto it = strokes.begin(); it != strokes.end(); )
        {
            if (it->selected)
                it = strokes.erase(it);
            else
                ++it;
        }
    }

    Windows::Foundation::Rect Class::SelectionBounds()
    {
        float left = FLT_MAX, top = FLT_MAX;
        float right = -FLT_MAX, bottom = -FLT_MAX;

        for (const auto& stroke : m_pages[m_currentPage])
        {
            if (!stroke.selected) continue;
            for (const auto& p : stroke.points)
            {
                left = (std::min)(left, p.x);
                right = (std::max)(right, p.x);
                top = (std::min)(top, p.y);
                bottom = (std::max)(bottom, p.y);
            }
        }        
        if (left > right) return { 0, 0, 0, 0 }; // nothing selected

        float pad = 8.0f;
        return { left * m_zoom + m_offsetX - pad,
                 top * m_zoom + m_offsetY - pad,
                 (right - left) * m_zoom + 2 * pad,
                 (bottom - top) * m_zoom + 2 * pad };
    }

    void Class::ClearSelection()
    {
        for (auto& stroke : m_pages[m_currentPage])
            stroke.selected = false;
        m_lasso.clear();
        m_moving = false;
    }

    void Class::SetPage(winrt::hstring const& pageId)
    {
        ClearSelection();
        m_drawing = false;
        LoadPage(pageId);
        m_currentPage = pageId;
        Render();
    }

    void Class::SetPen(uint32_t color, bool highlighter)
    {
        m_penColor = color;
        m_highlighter = highlighter;
    }

    void Class::OpenNotebook(winrt::hstring const& path)
    {
        CloseNotebook();

        auto file = winrt::to_string(path);
        char const* sql =
            "CREATE TABLE IF NOT EXISTS pages (id TEXT PRIMARY KEY, strokes BLOB NOT NULL);";

        if (sqlite3_open(file.c_str(), &m_db) != SQLITE_OK ||
            sqlite3_exec(m_db, sql, nullptr, nullptr, nullptr) != SQLITE_OK)
        {
            CloseNotebook();
            throw winrt::hresult_error(E_FAIL, L"Could not open notebook");
        }
    }

    void Class::CloseNotebook()
    {
        sqlite3_close(m_db);   // safe when m_db is null
        m_db = nullptr;
    }

    void Class::SavePage(winrt::hstring const& pageId)
    {
        if (!m_db) throw winrt::hresult_error(E_FAIL, L"No notebook is open");

        auto id = winrt::to_string(pageId);
        auto bytes = Serialize(m_pages[pageId]);

        sqlite3_stmt* stmt{};
        if (sqlite3_prepare_v2(m_db, "INSERT OR REPLACE INTO pages VALUES (?, ?);",
            -1, &stmt, nullptr) != SQLITE_OK)
            throw winrt::hresult_error(E_FAIL, L"Could not prepare save");

        bool ok =
            sqlite3_bind_text(stmt, 1, id.c_str(), -1, SQLITE_TRANSIENT) == SQLITE_OK &&
            sqlite3_bind_blob(stmt, 2, bytes.data(), static_cast<int>(bytes.size()),
                SQLITE_TRANSIENT) == SQLITE_OK &&
            sqlite3_step(stmt) == SQLITE_DONE;

        sqlite3_finalize(stmt);   // runs whether or not the save worked
        if (!ok) throw winrt::hresult_error(E_FAIL, L"Could not save page");
    }

    void Class::LoadPage(winrt::hstring const& pageId)
    {
        if (!m_db) return;

        sqlite3_stmt* stmt{};
        if (sqlite3_prepare_v2(m_db, "SELECT strokes FROM pages WHERE id = ?;",
            -1, &stmt, nullptr) != SQLITE_OK)
            throw winrt::hresult_error(E_FAIL, L"Could not prepare load");

        auto id = winrt::to_string(pageId);
        int result = sqlite3_bind_text(stmt, 1, id.c_str(), -1, SQLITE_TRANSIENT);
        if (result == SQLITE_OK) result = sqlite3_step(stmt);

        std::vector<uint8_t> bytes;
        if (result == SQLITE_ROW)
        {
            auto data = static_cast<uint8_t const*>(sqlite3_column_blob(stmt, 0));
            int size = sqlite3_column_bytes(stmt, 0);
            if (data) bytes.assign(data, data + size);
        }
        sqlite3_finalize(stmt);   // bytes is our own copy, so this is safe

        if (result == SQLITE_ROW)
            m_pages[pageId] = Deserialize(bytes);
        else if (result != SQLITE_DONE)   // SQLITE_DONE means a new page
            throw winrt::hresult_error(E_FAIL, L"Could not load page");
    }

    winrt::com_array<uint8_t> Class::GetPageData(winrt::hstring const& pageId)
    {
        if (m_pages.find(pageId) == m_pages.end())
            LoadPage(pageId);

        auto bytes = Serialize(m_pages[pageId]);
        return winrt::com_array<uint8_t>(bytes.begin(), bytes.end());
    }

    void Class::SetPageData(winrt::hstring const& pageId, winrt::array_view<uint8_t const> data)
    {
        std::vector<uint8_t> bytes(data.begin(), data.end());
        m_pages[pageId] = Deserialize(bytes);
        SavePage(pageId);
    }
}
