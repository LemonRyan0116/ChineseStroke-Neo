#include <onnxruntime_cxx_api.h>
#include <algorithm>
#include <cmath>
#include <cstdint>

namespace
{
    constexpr int VocabularySize = 8192;
    constexpr int ContextLength = 64;

    Ort::SessionOptions CpuOptions()
    {
        Ort::SessionOptions options;
        options.SetIntraOpNumThreads(1);
        options.SetInterOpNumThreads(1);
        options.SetExecutionMode(ORT_SEQUENTIAL);
        options.AddConfigEntry("session.intra_op.allow_spinning", "0");
        options.DisableCpuMemArena();
        options.DisableMemPattern();
        return options;
    }

    struct Transformer
    {
        Ort::Env env{ORT_LOGGING_LEVEL_ERROR, "Neo"};
        Ort::Session session{nullptr};
        Ort::MemoryInfo memory = Ort::MemoryInfo::CreateCpu(OrtDeviceAllocator, OrtMemTypeDefault);

        explicit Transformer(const wchar_t* path)
        {
            env.DisableTelemetryEvents();
            session = Ort::Session(env, path, CpuOptions());
        }
    };
}

extern "C" __declspec(dllexport) void* NeoTransformerOpen(const wchar_t* path) noexcept
{
    try { return new Transformer(path); }
    catch (...) { return nullptr; }
}

extern "C" __declspec(dllexport) int NeoTransformerRun(void* model, int64_t* tokens, int length,
                                                        float* scores, int capacity) noexcept
{
    if (!model || !tokens || !scores || length < 1 || length > ContextLength || capacity != VocabularySize)
        return 0;
    try
    {
        auto& engine = *static_cast<Transformer*>(model);
        const int64_t shape[] = {1, length};
        auto input = Ort::Value::CreateTensor<int64_t>(engine.memory, tokens, length, shape, 2);
        const char* inputs[] = {"tokens"};
        const char* outputs[] = {"logits"};
        auto values = engine.session.Run(Ort::RunOptions{nullptr}, inputs, &input, 1, outputs, 1);
        const auto info = values.front().GetTensorTypeAndShapeInfo();
        if (info.GetElementType() != ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT || info.GetElementCount() != VocabularySize)
            return 0;
        const float* logits = values.front().GetTensorData<float>();
        if (!std::all_of(logits, logits + capacity, [](float value) { return std::isfinite(value); }))
            return 0;
        std::copy_n(logits, capacity, scores);
        return 1;
    }
    catch (...) { return 0; }
}

extern "C" __declspec(dllexport) void NeoTransformerClose(void* model) noexcept
{
    delete static_cast<Transformer*>(model);
}
