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
    };
}

namespace winrt::MemoEngine::factory_implementation
{
    struct Class : ClassT<Class, implementation::Class>
    {
    };
}
