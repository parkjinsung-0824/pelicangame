using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Pelican
{
    /// 바다 해안 거품이 움직이는 것(펠리컨·생물·물건·배) 위에 생기지 않게 하는 URP 렌더러 기능
    /// - 불투명 물체를 다 그린 뒤, 렌더링 레이어 표시(NoFoamMarker 가 붙임)가 있는 렌더러만 _NoFoamMask 에 "눈 깊이"로 그림
    /// - 바다 셰이더는 그 자리의 바닥 깊이와 같으면 (= 그 물체가 바로 보이는 자리면) 거품을 안 그림
    /// PC_Renderer 에 추가되어 있어야 함
    public class NoFoamMaskFeature : ScriptableRendererFeature
    {
        [Tooltip("Hidden/Pelican/NoFoamMask (빌드에 셰이더가 빠지지 않게 여기서 참조)")]
        public Shader maskShader;

        /// 렌더링 레이어 번호 (Light Layer 7). 이 표시가 있는 렌더러는 거품 제외
        public const int Bit = 7;
        public static uint LayerBits { get { return 1u << Bit; } }

        Material mat;
        MaskPass pass;

        public override void Create()
        {
            if (maskShader == null) maskShader = Shader.Find("Hidden/Pelican/NoFoamMask");
            pass = new MaskPass();
            pass.renderPassEvent = RenderPassEvent.AfterRenderingOpaques;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (maskShader == null) return;
            var ct = renderingData.cameraData.cameraType;
            if (ct == CameraType.Preview || ct == CameraType.Reflection) return;
            if (mat == null) mat = CoreUtils.CreateEngineMaterial(maskShader);
            pass.mat = mat;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(mat);
            mat = null;
        }

        class MaskPass : ScriptableRenderPass
        {
            public Material mat;
            static readonly int MaskId = Shader.PropertyToID("_NoFoamMask");
            static readonly List<ShaderTagId> Tags = new List<ShaderTagId>
            {
                new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"), new ShaderTagId("SRPDefaultUnlit")
            };

            class PassData { public RendererListHandle list; }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (mat == null) return;
                var rd = frameData.Get<UniversalRenderingData>();
                var cd = frameData.Get<UniversalCameraData>();
                var ld = frameData.Get<UniversalLightData>();

                var cdesc = cd.cameraTargetDescriptor;
                cdesc.msaaSamples = 1;
                cdesc.depthBufferBits = 0;
                cdesc.depthStencilFormat = GraphicsFormat.None;
                cdesc.graphicsFormat = GraphicsFormat.R32_SFloat;
                TextureHandle col = UniversalRenderer.CreateRenderGraphTexture(renderGraph, cdesc, "_NoFoamMask", true);

                var ddesc = cd.cameraTargetDescriptor;
                ddesc.msaaSamples = 1;
                ddesc.graphicsFormat = GraphicsFormat.None;
                ddesc.depthStencilFormat = GraphicsFormat.D24_UNorm_S8_UInt;
                TextureHandle dep = UniversalRenderer.CreateRenderGraphTexture(renderGraph, ddesc, "_NoFoamMaskDepth", true);

                var ds = RenderingUtils.CreateDrawingSettings(Tags, rd, cd, ld, SortingCriteria.CommonOpaque);
                ds.overrideMaterial = mat;
                ds.overrideMaterialPassIndex = 0;
                var fs = new FilteringSettings(RenderQueueRange.opaque, ~0, LayerBits);
                var rlp = new RendererListParams(rd.cullResults, ds, fs);

                using (var b = renderGraph.AddRasterRenderPass<PassData>("Pelican 거품 제외 마스크", out var data))
                {
                    data.list = renderGraph.CreateRendererList(rlp);
                    b.UseRendererList(data.list);
                    b.SetRenderAttachment(col, 0, AccessFlags.Write);
                    b.SetRenderAttachmentDepth(dep, AccessFlags.Write);
                    b.SetGlobalTextureAfterPass(col, MaskId);
                    b.SetRenderFunc((PassData d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.list));
                }
            }
        }
    }
}
