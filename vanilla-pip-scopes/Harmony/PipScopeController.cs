using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace VanillaPipScopes
{
    /// <summary>
    /// Renders a second world camera into a circular UI lens while vanilla keeps rendering
    /// the weapon and its physical scope at the normal field of view.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    internal sealed class PipScopeController : MonoBehaviour
    {
        private const int WeaponLayerMask = 1 << 10;
        private const int TextureSize = 512;

        private EntityPlayerLocal player;
        private Camera sourceCamera;
        private Camera lensCamera;
        private RenderTexture lensTexture;
        private Canvas canvas;
        private RectTransform lensRoot;
        private RawImage lensImage;

        private Texture2D glassTexture;
        private Texture2D reticleTexture;
        private Sprite glassSprite;
        private Sprite reticleSprite;

        private int currentResolution;
        private float currentMagnification;
        private float currentLensScale;
        private int previousScreenHeight;
        private bool isVisible;

        private void Awake()
        {
            player = GetComponent<EntityPlayerLocal>();
            CreateInterface();
            SetVisible(false);
        }

        private void LateUpdate()
        {
            if (!TryReadScopeSettings(out float magnification, out float lensScale, out int resolution))
            {
                SetVisible(false);
                return;
            }

            Camera playerCamera = player.playerCamera;
            if (playerCamera == null)
            {
                SetVisible(false);
                return;
            }

            if (sourceCamera != playerCamera || lensTexture == null || currentResolution != resolution)
            {
                CreateLensCamera(playerCamera, resolution);
            }

            float effectiveMagnification = GetEffectiveMagnification(magnification);
            if (!Mathf.Approximately(currentMagnification, effectiveMagnification))
            {
                currentMagnification = effectiveMagnification;
            }

            if (!Mathf.Approximately(currentLensScale, lensScale) || previousScreenHeight != Screen.height)
            {
                currentLensScale = lensScale;
                previousScreenHeight = Screen.height;
                ResizeLens();
            }

            bool isScopedAiming = player.bFirstPersonView && player.AimingGun;
            if (isScopedAiming)
            {
                // Run after vanilla camera updates so the world around the scope never inherits
                // the scope's zoom, including while the weapon is moving into its aim position.
                sourceCamera.fieldOfView = player.GetCameraFOV();
            }

            bool shouldRender = isScopedAiming && !IsZoomTransitioning();
            SetVisible(shouldRender);
            if (!shouldRender)
            {
                return;
            }

            SyncLensCamera();
        }

        private bool TryReadScopeSettings(out float magnification, out float lensScale, out int resolution)
        {
            if (player == null || player.inventory == null || player.inventory.holdingItemItemValue == null)
            {
                magnification = 0f;
                lensScale = 0f;
                resolution = 0;
                return false;
            }

            return TryGetScopeSettings(player.inventory.holdingItemItemValue, out magnification, out lensScale, out resolution);
        }

        internal static bool TryGetScopeSettings(ItemValue itemValue, out float magnification, out float lensScale, out int resolution)
        {
            magnification = 0f;
            lensScale = 0f;
            resolution = 0;

            if (itemValue == null)
            {
                return false;
            }

            string magnificationValue = itemValue.GetPropertyOverride("PipMagnification", string.Empty);
            if (float.TryParse(magnificationValue, NumberStyles.Float, CultureInfo.InvariantCulture, out magnification) && magnification > 1f)
            {
                ReadDisplaySettings(itemValue, out lensScale, out resolution);
                return true;
            }

            for (int i = 0; i < itemValue.ModificationCount; i++)
            {
                ItemValue modification = itemValue.GetModification(i);
                if (!(modification?.ItemClass is ItemClassModifier))
                {
                    continue;
                }

                switch (modification.ItemClass.GetItemName())
                {
                    case "modGunScopeSmall":
                        magnification = 2f;
                        lensScale = 0.38f;
                        resolution = 768;
                        return true;
                    case "modGunScopeMedium":
                        magnification = 4f;
                        lensScale = 0.44f;
                        resolution = 768;
                        return true;
                    case "modGunScopeLarge":
                        magnification = 8f;
                        lensScale = 0.50f;
                        resolution = 768;
                        return true;
                }
            }

            return false;
        }

        private static void ReadDisplaySettings(ItemValue itemValue, out float lensScale, out int resolution)
        {
            string lensScaleValue = itemValue.GetPropertyOverride("PipLensScale", "0.44");
            if (!float.TryParse(lensScaleValue, NumberStyles.Float, CultureInfo.InvariantCulture, out lensScale))
            {
                lensScale = 0.44f;
            }

            string resolutionValue = itemValue.GetPropertyOverride("PipResolution", "768");
            if (!int.TryParse(resolutionValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out resolution))
            {
                resolution = 768;
            }

            lensScale = Mathf.Clamp(lensScale, 0.2f, 0.8f);
            resolution = Mathf.Clamp(resolution, 256, 2048);
        }

        private void CreateLensCamera(Camera newSourceCamera, int resolution)
        {
            DestroyLensCamera();

            sourceCamera = newSourceCamera;
            currentResolution = resolution;
            lensTexture = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32)
            {
                name = "VanillaPipScopes_RenderTexture",
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false
            };
            lensTexture.Create();

            GameObject cameraObject = new GameObject("VanillaPipScopes_Camera");
            cameraObject.transform.SetParent(sourceCamera.transform, false);
            lensCamera = cameraObject.AddComponent<Camera>();
            lensCamera.CopyFrom(sourceCamera);
            lensCamera.targetTexture = lensTexture;
            lensCamera.aspect = 1f;
            lensCamera.rect = new Rect(0f, 0f, 1f, 1f);
            lensCamera.depth = sourceCamera.depth - 1f;
            lensCamera.cullingMask = sourceCamera.cullingMask & ~WeaponLayerMask;
            lensCamera.enabled = false;
            lensImage.texture = lensTexture;
        }

        private void SyncLensCamera()
        {
            lensCamera.nearClipPlane = sourceCamera.nearClipPlane;
            lensCamera.farClipPlane = sourceCamera.farClipPlane;
            lensCamera.clearFlags = sourceCamera.clearFlags;
            lensCamera.backgroundColor = sourceCamera.backgroundColor;
            lensCamera.cullingMask = sourceCamera.cullingMask & ~WeaponLayerMask;
            lensCamera.fieldOfView = CalculateMagnifiedFov(sourceCamera.fieldOfView, currentMagnification, currentLensScale);
        }

        private bool IsZoomTransitioning()
        {
            return TryGetZoomData(out ItemActionZoom.ItemActionDataZoom zoom) && zoom.bZoomInProgress;
        }

        private float GetEffectiveMagnification(float maximumMagnification)
        {
            if (!TryGetZoomData(out ItemActionZoom.ItemActionDataZoom zoom) ||
                zoom.MaxZoomIn == zoom.MaxZoomOut)
            {
                return maximumMagnification;
            }

            float zoomPosition = Mathf.InverseLerp(zoom.MaxZoomOut, zoom.MaxZoomIn, zoom.CurrentZoom);
            return Mathf.Lerp(maximumMagnification * 0.5f, maximumMagnification, zoomPosition);
        }

        private bool TryGetZoomData(out ItemActionZoom.ItemActionDataZoom zoom)
        {
            zoom = null;
            if (player.inventory?.holdingItemData?.actionData == null ||
                player.inventory.holdingItemData.actionData.Count <= 1)
            {
                return false;
            }

            zoom = player.inventory.holdingItemData.actionData[1] as ItemActionZoom.ItemActionDataZoom;
            return zoom != null;
        }

        private static float CalculateMagnifiedFov(float fieldOfView, float magnification, float lensScale)
        {
            float halfAngle = fieldOfView * Mathf.Deg2Rad * 0.5f;
            return 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(halfAngle) * lensScale / magnification);
        }

        private void CreateInterface()
        {
            GameObject canvasObject = new GameObject("VanillaPipScopes_Canvas");
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            glassTexture = CreateGlassTexture();
            reticleTexture = CreateReticleTexture();
            glassSprite = CreateSprite(glassTexture);
            reticleSprite = CreateSprite(reticleTexture);

            GameObject lensObject = new GameObject("Lens");
            lensObject.transform.SetParent(canvasObject.transform, false);
            lensRoot = lensObject.AddComponent<RectTransform>();
            lensRoot.anchorMin = new Vector2(0.5f, 0.5f);
            lensRoot.anchorMax = new Vector2(0.5f, 0.5f);
            lensRoot.pivot = new Vector2(0.5f, 0.5f);
            lensRoot.anchoredPosition = Vector2.zero;

            lensImage = lensObject.AddComponent<CircularRawImage>();
            lensImage.color = Color.white;
            lensImage.raycastTarget = false;

            AddOverlay(lensObject.transform, "LensGlass", glassSprite);
            AddOverlay(lensObject.transform, "Reticle", reticleSprite);
        }

        private static void AddOverlay(Transform parent, string name, Sprite sprite)
        {
            GameObject overlayObject = new GameObject(name);
            overlayObject.transform.SetParent(parent, false);
            RectTransform overlayRect = overlayObject.AddComponent<RectTransform>();
            Stretch(overlayRect);
            Image overlay = overlayObject.AddComponent<Image>();
            overlay.sprite = sprite;
            overlay.color = Color.white;
            overlay.raycastTarget = false;
        }

        private static void Stretch(RectTransform rectTransform)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        private void ResizeLens()
        {
            float diameter = Mathf.Round(Screen.height * currentLensScale);
            lensRoot.sizeDelta = new Vector2(diameter, diameter);
        }

        /// <summary>
        /// Vanilla scales aim sensitivity by the player camera's FOV inside PlayerMoveController.Update,
        /// but LateUpdate widens that FOV for the view around the lens. Called before that update to put
        /// back the zoom FOV vanilla set, so scoped aiming keeps vanilla sensitivity. Returns whether it
        /// changed the FOV.
        /// </summary>
        internal bool UseZoomFovForInput()
        {
            if (!isVisible || sourceCamera == null || !player.bFirstPersonView || !player.AimingGun ||
                !TryGetZoomData(out ItemActionZoom.ItemActionDataZoom zoom))
            {
                return false;
            }

            sourceCamera.fieldOfView = (int)zoom.CurrentZoom;
            return true;
        }

        /// <summary>
        /// Called after PlayerMoveController.Update when UseZoomFovForInput changed the FOV. Aiming can
        /// stop inside that update (sprinting, swapping weapons, activating something), and vanilla then
        /// starts its FOV animation from the current FOV. Start it from the wide FOV the player actually
        /// saw, so the screen doesn't flash to the scope's zoom.
        /// </summary>
        internal void RestoreWideFov()
        {
            if (sourceCamera == null)
            {
                return;
            }

            float wideFov = player.GetCameraFOV();
            if (!player.AimingGun)
            {
                player.lerpCameraStartFOV = wideFov;
            }

            sourceCamera.fieldOfView = wideFov;
        }

        private void SetVisible(bool visible)
        {
            isVisible = visible;
            if (canvas != null && canvas.gameObject.activeSelf != visible)
            {
                canvas.gameObject.SetActive(visible);
            }

            if (lensCamera != null)
            {
                lensCamera.enabled = visible;
            }
        }

        private static Texture2D CreateGlassTexture()
        {
            Texture2D texture = NewTexture("VanillaPipScopes_Glass");
            Color32[] pixels = new Color32[TextureSize * TextureSize];
            float center = (TextureSize - 1) * 0.5f;

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float nx = (x - center) / center;
                    float ny = (y - center) / center;
                    float radius = Mathf.Sqrt(nx * nx + ny * ny);
                    if (radius > 1f)
                    {
                        pixels[y * TextureSize + x] = Color.clear;
                        continue;
                    }

                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, radius));
                    float highlightDistance = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.38f, 0.42f));
                    float highlight = Mathf.Clamp01(1f - highlightDistance / 0.28f);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(edge * 0.82f + highlight * 0.10f) * 255f);
                    byte red = (byte)Mathf.RoundToInt(Mathf.Lerp(8f, 110f, highlight));
                    byte green = (byte)Mathf.RoundToInt(Mathf.Lerp(16f, 145f, highlight));
                    byte blue = (byte)Mathf.RoundToInt(Mathf.Lerp(22f, 165f, highlight));
                    pixels[y * TextureSize + x] = new Color32(red, green, blue, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D CreateReticleTexture()
        {
            Texture2D texture = NewTexture("VanillaPipScopes_Reticle");
            Color32[] pixels = new Color32[TextureSize * TextureSize];
            Color32 line = new Color32(18, 18, 16, 235);
            int center = TextureSize / 2;
            int gap = 9;

            DrawLine(pixels, center, 58, center, center - gap, 2, line);
            DrawLine(pixels, center, center + gap, center, TextureSize - 58, 2, line);
            DrawLine(pixels, 58, center, center - gap, center, 2, line);
            DrawLine(pixels, center + gap, center, TextureSize - 58, center, 2, line);

            for (int offset = 42; offset <= 126; offset += 42)
            {
                DrawLine(pixels, center - 6, center + offset, center + 6, center + offset, 2, line);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void DrawLine(Color32[] pixels, int x0, int y0, int x1, int y1, int thickness, Color32 color)
        {
            if (x0 == x1)
            {
                for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
                {
                    for (int x = x0 - thickness / 2; x <= x0 + thickness / 2; x++)
                    {
                        pixels[y * TextureSize + x] = color;
                    }
                }
                return;
            }

            for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
            {
                for (int y = y0 - thickness / 2; y <= y0 + thickness / 2; y++)
                {
                    pixels[y * TextureSize + x] = color;
                }
            }
        }

        private static Texture2D NewTexture(string name)
        {
            return new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static Sprite CreateSprite(Texture2D texture)
        {
            return Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f);
        }

        private void DestroyLensCamera()
        {
            if (lensCamera != null)
            {
                Destroy(lensCamera.gameObject);
                lensCamera = null;
            }

            if (lensTexture != null)
            {
                lensTexture.Release();
                Destroy(lensTexture);
                lensTexture = null;
            }
        }

        private void OnDestroy()
        {
            DestroyLensCamera();
            Destroy(glassSprite);
            Destroy(reticleSprite);
            Destroy(glassTexture);
            Destroy(reticleTexture);
            if (canvas != null)
            {
                Destroy(canvas.gameObject);
            }
        }
    }
}
