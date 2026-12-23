#include <windows.h>
#include <d3d11.h>
#include "xess_d3d11.h"

struct Frame {
    ID3D11Resource *color, *velocity, *depth, *output;
    float jx, jy, mvx, mvy;
    unsigned w, h, outW, outH, quality, reset;
};

static Frame frames[4];
static xess_context_handle_t ctx;
static unsigned curW, curH, curQ;
static volatile int status = 0;
static HMODULE self, xess;

#define FN(name) auto p_##name = (decltype(&name))GetProcAddress(xess, #name); if (!p_##name) { status = -1000; return; }

static void __stdcall OnRender(int id)
{
    Frame f = frames[id & 3];
    if (!f.color || !f.velocity || !f.depth || !f.output) return;
    if (!xess) {
        wchar_t path[MAX_PATH];
        GetModuleFileNameW(self, path, MAX_PATH);
        wcscpy(wcsrchr(path, L'\\') + 1, L"libxess_dx11.dll");
        xess = LoadLibraryW(path);
        if (!xess) { status = -1001; return; }
    }
    FN(xessD3D11CreateContext) FN(xessD3D11Init) FN(xessD3D11Execute)
    FN(xessSetVelocityScale) FN(xessDestroyContext)

    ID3D11Device *device; ID3D11DeviceContext *dc;
    f.color->GetDevice(&device);
    device->GetImmediateContext(&dc);
    dc->OMSetRenderTargets(0, nullptr, nullptr); // lepas input dari render target

    if (!ctx || curW != f.outW || curH != f.outH || curQ != f.quality) {
        if (ctx) { p_xessDestroyContext(ctx); ctx = nullptr; }
        status = p_xessD3D11CreateContext(device, &ctx);
        if (status >= 0) {
            xess_d3d11_init_params_t init = {};
            init.outputResolution.x = f.outW;
            init.outputResolution.y = f.outH;
            init.qualitySetting = (xess_quality_settings_t)f.quality;
            init.initFlags = XESS_INIT_FLAG_INVERTED_DEPTH | XESS_INIT_FLAG_LDR_INPUT_COLOR;
            status = p_xessD3D11Init(ctx, &init);
        }
        curW = f.outW; curH = f.outH; curQ = f.quality; f.reset = 1;
        if (status < 0 && ctx) { p_xessDestroyContext(ctx); ctx = nullptr; curQ = 0; }
    }
    if (ctx) {
        p_xessSetVelocityScale(ctx, f.mvx, f.mvy);
        xess_d3d11_execute_params_t e = {};
        e.pColorTexture = f.color; e.pVelocityTexture = f.velocity;
        e.pDepthTexture = f.depth; e.pOutputTexture = f.output;
        e.jitterOffsetX = f.jx; e.jitterOffsetY = f.jy;
        e.exposureScale = 1; e.resetHistory = f.reset;
        e.inputWidth = f.w; e.inputHeight = f.h;
        status = p_xessD3D11Execute(ctx, &e);
    }
    dc->Release(); device->Release();
}

extern "C" {
__declspec(dllexport) void SetFrame(int id, const Frame *f) { frames[id & 3] = *f; }
__declspec(dllexport) void *GetRenderEvent() { return (void *)OnRender; }
__declspec(dllexport) int GetStatus() { return status; }
}
BOOL WINAPI DllMain(HINSTANCE h, DWORD, LPVOID) { self = h; return TRUE; }
