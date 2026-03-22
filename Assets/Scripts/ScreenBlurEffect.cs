using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(Camera))]
public class ScreenBlurEffect : MonoBehaviour
{
    public Shader blurShader;

    [Range(1, 4)] public int downsample = 2;
    [Range(1, 6)] public int iterations = 2;
    [Range(0.2f, 3f)] public float blurSize = 1f;

    [Header("Distance Mask")]
    [Min(0f)] public float clearDistance = 8f;
    [Min(0.1f)] public float blurTransition = 12f;

    private Material _material;
    private Camera _cam;

    private Material BlurMaterial
    {
        get
        {
            if (_material == null)
            {
                if (blurShader == null)
                {
                    blurShader = Shader.Find("Hidden/Custom/ScreenBlur");
                }

                if (blurShader == null)
                {
                    return null;
                }

                _material = new Material(blurShader);
                _material.hideFlags = HideFlags.HideAndDontSave;
            }

            return _material;
        }
    }

    private void OnDisable()
    {
        if (_material != null)
        {
            DestroyImmediate(_material);
            _material = null;
        }
    }

    private void OnEnable()
    {
        EnsureDepthTextureMode();
    }

    private void OnValidate()
    {
        EnsureDepthTextureMode();
    }

    private void EnsureDepthTextureMode()
    {
        if (_cam == null)
        {
            _cam = GetComponent<Camera>();
        }

        if (_cam != null)
        {
            _cam.depthTextureMode |= DepthTextureMode.Depth;
        }
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        Material mat = BlurMaterial;
        if (mat == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        int div = Mathf.Clamp(downsample, 1, 4);
        int width = Mathf.Max(1, source.width / div);
        int height = Mathf.Max(1, source.height / div);

        RenderTexture rt1 = RenderTexture.GetTemporary(width, height, 0, source.format);
        RenderTexture rt2 = RenderTexture.GetTemporary(width, height, 0, source.format);

        Graphics.Blit(source, rt1);

        int iter = Mathf.Clamp(iterations, 1, 6);
        for (int i = 0; i < iter; i++)
        {
            mat.SetFloat("_BlurSize", blurSize + i * 0.15f);
            Graphics.Blit(rt1, rt2, mat, 0);
            Graphics.Blit(rt2, rt1, mat, 1);
        }

        mat.SetFloat("_ClearDistance", Mathf.Max(0f, clearDistance));
        mat.SetFloat("_BlurTransition", Mathf.Max(0.1f, blurTransition));
        mat.SetTexture("_BlurTex", rt1);
        Graphics.Blit(source, destination, mat, 2);

        RenderTexture.ReleaseTemporary(rt1);
        RenderTexture.ReleaseTemporary(rt2);
    }
}
