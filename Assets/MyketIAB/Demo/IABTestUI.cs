using UnityEngine;
using System;
using System.Collections.Generic;
using MyketPlugin;

public class IABTestUI : MonoBehaviour
{
#if UNITY_ANDROID

    // Enter all the available skus from the Myket Developer Portal in this array so that item information can be fetched for them
    string[] skus = { "com.fanafzar.myketplugin.test1"
                , "com.fanafzar.myketplugin.test2"
                , "com.fanafzar.myketplugin.test3"
                , "com.fanafzar.myketplugin.monthly_subscribtion_test"
                , "com.fanafzar.myketplugin.annually_subscribtion_test"};

    private readonly Dictionary<string, MyketPurchase> purchasedProducts = new Dictionary<string, MyketPurchase>();

    private Vector2 scrollPosition = Vector2.zero;

    // Extracted Log Panel
    private readonly LogPanel logPanel = new LogPanel();

    // Touch / Drag Scrolling state
    private enum DragTarget
    {
        None,
        LogPanel,
        Buttons
    }

    private DragTarget currentDragTarget = DragTarget.None;
    private DragTarget lastDragTarget = DragTarget.None;
    private Vector2 touchStartPos = Vector2.zero;
    private Vector2 lastTouchPos = Vector2.zero;
    private bool isDragging = false;
    private bool justFinishedDrag = false;
    private float scrollVelocity = 0f;
    private const float DragThreshold = 10f;

    private Rect buttonsRect;

    void OnEnable()
    {
        logPanel.OnEnable();
        IABEventManager.purchaseSucceededEvent += OnPurchaseSucceeded;
        IABEventManager.queryPurchasesSucceededEvent += OnPurchasesReceived;
        IABEventManager.queryInventorySucceededEvent += OnInventoryReceived;
        IABEventManager.consumePurchaseSucceededEvent += OnConsumePurchaseSucceeded;
    }

    void OnDisable()
    {
        logPanel.OnDisable();
        IABEventManager.purchaseSucceededEvent -= OnPurchaseSucceeded;
        IABEventManager.queryPurchasesSucceededEvent -= OnPurchasesReceived;
        IABEventManager.queryInventorySucceededEvent -= OnInventoryReceived;
        IABEventManager.consumePurchaseSucceededEvent -= OnConsumePurchaseSucceeded;
    }

    private void OnPurchaseSucceeded(MyketPurchase purchase)
    {
        if (purchase != null && !string.IsNullOrEmpty(purchase.ProductId))
        {
            purchasedProducts[purchase.ProductId] = purchase;
        }
    }

    private void OnPurchasesReceived(List<MyketPurchase> purchases)
    {
        if (purchases == null) return;
        foreach (var p in purchases)
        {
            if (p != null && !string.IsNullOrEmpty(p.ProductId))
            {
                purchasedProducts[p.ProductId] = p;
            }
        }
    }

    private void OnInventoryReceived(List<MyketPurchase> purchases, List<MyketSkuInfo> skus)
    {
        OnPurchasesReceived(purchases);
    }

    private void OnConsumePurchaseSucceeded(MyketPurchase purchase)
    {
        if (purchase != null && !string.IsNullOrEmpty(purchase.ProductId))
        {
            purchasedProducts.Remove(purchase.ProductId);
        }
    }

    void Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        EnableEdgeToEdge();
#endif
        Debug.Log("IAB Test Scene started. Tap buttons below to perform billing actions.");
    }

    void Update()
    {
        HandleTouchScrolling();
    }

    void LateUpdate()
    {
        justFinishedDrag = false;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// Enables edge-to-edge window layout with transparent system bars and display cutout support.
    /// </summary>
    private void EnableEdgeToEdge()
    {
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                        {
                            // 1. Extend into cutout areas (API 28+ SHORT_EDGES)
                            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                            {
                                int sdkInt = version.GetStatic<int>("SDK_INT");
                                if (sdkInt >= 28)
                                {
                                    using (var layoutParams = window.Call<AndroidJavaObject>("getAttributes"))
                                    {
                                        layoutParams.Set<int>("layoutInDisplayCutoutMode", 1);
                                        window.Call("setAttributes", layoutParams);
                                    }
                                }
                            }

                            // 2. Draw behind system bars with transparent status & navigation bars
                            int flagDrawsSystemBarBackgrounds = unchecked((int)0x80000000);
                            int flagTranslucentStatus = 0x04000000;
                            int flagTranslucentNavigation = 0x08000000;
                            window.Call("addFlags", flagDrawsSystemBarBackgrounds);
                            window.Call("clearFlags", flagTranslucentStatus | flagTranslucentNavigation);

                            int systemUiVisibility = 0x00000100   // SYSTEM_UI_FLAG_LAYOUT_STABLE
                                                   | 0x00000200   // SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
                                                   | 0x00000400;  // SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN

                            using (var decorView = window.Call<AndroidJavaObject>("getDecorView"))
                            {
                                decorView.Call("setSystemUiVisibility", systemUiVisibility);
                            }

                            window.Call("setStatusBarColor", 0);
                            window.Call("setNavigationBarColor", 0);
                        }
                    }
                    catch (Exception innerEx)
                    {
                        Debug.LogWarning("[EdgeToEdge] Window setup warning: " + innerEx.Message);
                    }
                }));
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EdgeToEdge] Error enabling edge-to-edge: " + ex.Message);
        }
    }
#endif

    /// <summary>
    /// Computes the GUI Rect for safe area insets (respects notches, cutouts, and system bars).
    /// </summary>
    private Rect GetSafeAreaGuiRect()
    {
        Rect safeArea = Screen.safeArea;

        float guiX = safeArea.x;
        float guiY = Screen.height - (safeArea.y + safeArea.height);
        float guiWidth = safeArea.width;
        float guiHeight = safeArea.height;

        float horizontalMargin = Mathf.Clamp(Screen.width * 0.02f, 8f, 16f);
        float verticalMargin = Mathf.Clamp(Screen.height * 0.01f, 6f, 12f);

        return new Rect(
            guiX + horizontalMargin,
            guiY + verticalMargin,
            Mathf.Max(guiWidth - (horizontalMargin * 2f), 100f),
            Mathf.Max(guiHeight - (verticalMargin * 2f), 100f)
        );
    }

    /// <summary>
    /// Handles touch and mouse dragging over scrollable areas with smooth velocity decay.
    /// </summary>
    private void HandleTouchScrolling()
    {
        bool hasTouch = Input.touchCount > 0;
        Vector2 screenPos = hasTouch ? Input.GetTouch(0).position : (Vector2)Input.mousePosition;
        Vector2 guiPos = new Vector2(screenPos.x, Screen.height - screenPos.y);

        bool pointerDown = hasTouch ? (Input.GetTouch(0).phase == TouchPhase.Began) : Input.GetMouseButtonDown(0);
        bool pointerHeld = hasTouch ? (Input.GetTouch(0).phase == TouchPhase.Moved || Input.GetTouch(0).phase == TouchPhase.Stationary) : Input.GetMouseButton(0);
        bool pointerUp = hasTouch ? (Input.GetTouch(0).phase == TouchPhase.Ended || Input.GetTouch(0).phase == TouchPhase.Canceled) : Input.GetMouseButtonUp(0);

        if (pointerDown)
        {
            touchStartPos = screenPos;
            lastTouchPos = screenPos;
            isDragging = false;
            scrollVelocity = 0f;

            if (logPanel.Contains(guiPos))
            {
                currentDragTarget = DragTarget.LogPanel;
            }
            else if (buttonsRect.Contains(guiPos))
            {
                currentDragTarget = DragTarget.Buttons;
            }
            else
            {
                currentDragTarget = DragTarget.None;
            }
        }
        else if (pointerHeld)
        {
            if (currentDragTarget != DragTarget.None)
            {
                float totalDelta = screenPos.y - touchStartPos.y;
                if (!isDragging && Mathf.Abs(totalDelta) > DragThreshold)
                {
                    isDragging = true;
                }

                if (isDragging)
                {
                    float frameDelta = screenPos.y - lastTouchPos.y;
                    float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                    scrollVelocity = Mathf.Lerp(scrollVelocity, frameDelta / dt, 0.4f);

                    if (currentDragTarget == DragTarget.Buttons)
                    {
                        scrollPosition.y = Mathf.Max(0, scrollPosition.y + frameDelta);
                    }
                    else if (currentDragTarget == DragTarget.LogPanel)
                    {
                        logPanel.Scroll(frameDelta);
                    }
                }
            }
            lastTouchPos = screenPos;
        }
        else if (pointerUp)
        {
            if (isDragging)
            {
                justFinishedDrag = true;
            }

            lastDragTarget = currentDragTarget;
            isDragging = false;
            currentDragTarget = DragTarget.None;
        }

        // Apply momentum scrolling when pointer is released
        if (!isDragging && Mathf.Abs(scrollVelocity) > 15f)
        {
            float step = scrollVelocity * Time.unscaledDeltaTime;
            if (lastDragTarget == DragTarget.Buttons)
            {
                scrollPosition.y = Mathf.Max(0, scrollPosition.y + step);
            }
            else if (lastDragTarget == DragTarget.LogPanel)
            {
                logPanel.Scroll(step);
            }

            scrollVelocity = Mathf.Lerp(scrollVelocity, 0f, Time.unscaledDeltaTime * 6f);
        }
        else if (!isDragging)
        {
            scrollVelocity = 0f;
        }
    }

    void OnGUI()
    {
        GUI.skin.button.fixedHeight = 0;

        float scrollbarWidth = Mathf.Clamp(Screen.width * 0.045f, 22f, 44f);
        GUI.skin.verticalScrollbar.fixedWidth = scrollbarWidth;
        GUI.skin.verticalScrollbarThumb.fixedWidth = scrollbarWidth;

        Rect safeArea = GetSafeAreaGuiRect();

        GUILayout.BeginArea(safeArea);

        // 1. Draw extracted Log Panel at top
        float logPanelHeight = logPanel.Draw(safeArea);

        float spacing = 8f;
        GUILayout.Space(spacing);

        // 2. Buttons column below (constrained to remaining safe area height)
        float buttonsHeight = Mathf.Max(safeArea.height - logPanelHeight - spacing, 100f);
        buttonsRect = new Rect(safeArea.x, safeArea.y + logPanelHeight + spacing, safeArea.width, buttonsHeight);

        scrollPosition = GUILayout.BeginScrollView(
            scrollPosition,
            false,
            false,
            GUIStyle.none,
            GUI.skin.verticalScrollbar,
            GUILayout.Height(buttonsHeight)
        );

        GUI.skin.button.fixedHeight = Screen.height / 20;
        GUI.skin.button.fontSize = Mathf.Clamp(Screen.height / 45, 16, 24);

        if (Button("Initialize IAB"))
        {
            Debug.Log("Initializing IAB...");
            var key = "MIGfMA0GCSqGSIb3DQEBAQUAA4GNADCBiQKBgQCAUg0QXbGGu2vXQ2zinvvc6WKPxkax0ZMEsRdfh/DP7st8awKdyvWXSP761LPfH0jsF9rrYZWsA5Ov9iO1a3RyxfS5fVMKRGKTOuNW2N+t5rbpnf7ngBxHWUUlVSw1ODixYsoQ1AZ8fMjTOpcU72eR2yF0gAmW8hy5DYMXaMbiFwIDAQAB";
            MyketIAB.init(key);
        }

        if (Button("Query Inventory"))
        {
            Debug.Log("Querying inventory...");
            MyketIAB.queryInventory(skus);
        }

        if (Button("Query SkuDetails"))
        {
            Debug.Log("Querying SKU details...");
            MyketIAB.querySkuDetails(skus);
        }

        if (Button("Query Purchases"))
        {
            Debug.Log("Querying purchases...");
            MyketIAB.queryPurchases();
        }

        if (Button("Are subscriptions supported?"))
        {
            Debug.Log("subscriptions supported: " + MyketIAB.areSubscriptionsSupported());
        }

        if (Button("Purchase Product Test1"))
        {
            Debug.Log("Purchasing com.fanafzar.myketplugin.test1...");
            MyketIAB.purchaseProduct("com.fanafzar.myketplugin.test1");
        }

        if (Button("Purchase Product Test2"))
        {
            Debug.Log("Purchasing com.fanafzar.myketplugin.test2...");
            MyketIAB.purchaseProduct("com.fanafzar.myketplugin.test2");
        }

        if (Button("Consume Purchase Test1"))
        {
            Debug.Log("Consuming com.fanafzar.myketplugin.test1...");
            purchasedProducts.TryGetValue("com.fanafzar.myketplugin.test1", out var purchase);
            if (purchase != null)
            {
                MyketIAB.consumeProduct("com.fanafzar.myketplugin.test1", purchase);
            }
            else
            {
                Debug.LogWarning("com.fanafzar.myketplugin.test1 was not found in purchased items. Please purchase or query inventory first.");
            }
        }

        if (Button("Consume Purchase Test2"))
        {
            Debug.Log("Consuming com.fanafzar.myketplugin.test2...");
            purchasedProducts.TryGetValue("com.fanafzar.myketplugin.test2", out var purchase);
            if (purchase != null)
            {
                MyketIAB.consumeProduct("com.fanafzar.myketplugin.test2", purchase);
            }
            else
            {
                Debug.LogWarning("com.fanafzar.myketplugin.test2 was not found in purchased items. Please purchase or query inventory first.");
            }
        }

        if (Button("Consume Multiple Purchases"))
        {
            Debug.Log("Consuming multiple products...");
            var targetSkus = new string[] { "com.fanafzar.myketplugin.test1", "com.fanafzar.myketplugin.test2" };
            var skusToConsume = new List<string>();
            var purchasesToConsume = new List<MyketPurchase>();

            foreach (var sku in targetSkus)
            {
                if (purchasedProducts.TryGetValue(sku, out var p) && p != null)
                {
                    skusToConsume.Add(sku);
                    purchasesToConsume.Add(p);
                }
            }

            if (skusToConsume.Count > 0)
            {
                MyketIAB.consumeProducts(skusToConsume.ToArray(), purchasesToConsume.ToArray());
            }
            else
            {
                Debug.LogWarning("None of the target products were found in purchased items. Please purchase or query inventory first.");
            }
        }

        if (Button("Test Unavailable Item"))
        {
            Debug.Log("Purchasing unavailable item...");
            MyketIAB.purchaseProduct("com.fanafzar.myketplugin.unavailable");
        }

        if (Button("Purchase Monthly Subscription"))
        {
            Debug.Log("Purchasing monthly subscription...");
            MyketIAB.purchaseProduct("com.fanafzar.myketplugin.monthly_subscribtion_test", "subscription payload");
        }

        if (Button("Purchase Annually Subscription"))
        {
            Debug.Log("Purchasing annually subscription...");
            MyketIAB.purchaseProduct("com.fanafzar.myketplugin.annually_subscribtion_test", "subscription payload");
        }

        if (Button("Enable High Details Logs"))
        {
            Debug.Log("Enabling high details logs...");
            MyketIAB.enableLogging(true);
        }

        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.skin.button.fixedHeight = 0;
    }

    bool Button(string label)
    {
        GUILayout.Space(5);
        bool clicked = GUILayout.Button(label);
        if (isDragging || justFinishedDrag)
        {
            return false;
        }
        return clicked;
    }

#endif

}
