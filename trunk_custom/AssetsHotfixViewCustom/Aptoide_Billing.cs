using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ET
{
    // 与现有渠道一样在 Custom 中转；反射仅用于这里的安装包能力边界。
    // 不能直接引用 AptoidePaymentManager/Receipt/Config：老安装包没有这些 Mono 类型。
    internal static class AptoideBillingBridge
    {
        private const string UpdateMessage = "This app version does not support Aptoide payments. Please update the app.";

        private static Type ManagerType => typeof(Init).Assembly.GetType("AptoidePaymentManager", false);

        private static bool TryGetManager(bool create, out object manager)
        {
            manager = null;
            // iOS/其他平台不探测或创建 Android 支付组件，老包也不需要包含 SDK。
            if (Application.platform != RuntimePlatform.Android) return false;
            Type type = ManagerType;
            if (type == null) return false;
            manager = create
                ? type.GetMethod("GetOrCreate", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null)
                : type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            return manager != null;
        }

        private static object Call(object manager, string name, params object[] arguments)
        {
            MethodInfo method = manager.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
            if (method == null) throw new MissingMethodException(name);
            return method.Invoke(manager, arguments);
        }

        public static void Initialize(EventType.AptoideBillingInitialize args)
        {
            // 复制委托，不让安装包长期持有会被 PublishClass.Dispose 的事件参数。
            Action<string> error = args.Error;
            try
            {
                if (!TryGetManager(true, out object manager))
                {
                    if (args.StartConnection) error?.Invoke(UpdateMessage);
                    return;
                }
                manager.GetType().GetField("PendingPurchasesChanged").SetValue(manager, args.PendingChanged);
                manager.GetType().GetField("PaymentError").SetValue(manager, error);
                if (args.StartConnection)
                {
                    Call(manager, "InitializeBilling");
                    Call(manager, "RefreshPurchases");
                }
            }
            catch (Exception exception) { Report(exception, error); }
        }

        public static void Refresh()
        {
            try
            {
                if (TryGetManager(false, out object manager)) Call(manager, "RefreshPurchases");
            }
            catch (Exception exception) { Report(exception); }
        }

        public static void GetProduct(EventType.AptoideBillingGetProduct args)
        {
            AptoideProductInfo product = new AptoideProductInfo();
            try
            {
                if (TryGetManager(false, out object manager))
                {
                    product.Supported = true;
                    product.CanPurchase = (bool)Call(manager, "CanPurchase", args.ProductId);
                    product.Price = (string)Call(manager, "GetPrice", args.ProductId);
                }
            }
            catch (Exception exception) { Report(exception); }
            args.Result?.Invoke(product);
        }

        public static void Buy(EventType.AptoideBillingBuy args)
        {
            try
            {
                if (!TryGetManager(false, out object manager)) return;
                Call(manager, "Buy", args.ProductId, args.OrderId, args.AccountId);
            }
            catch (Exception exception) { Report(exception); }
        }

        public static void GetPending(EventType.AptoideBillingGetPending args)
        {
            List<AptoidePurchaseInfo> purchases = new List<AptoidePurchaseInfo>();
            try
            {
                if (TryGetManager(false, out object manager))
                {
                    Array pending = Call(manager, "GetPendingPurchases") as Array;
                    string prefix = "wj-aptoide:" + args.ServerId + ":" + args.RoleId + ":";
                    if (pending != null)
                    {
                        foreach (object receipt in pending)
                        {
                            if (receipt == null) continue;
                            Type type = receipt.GetType();
                            string order = type.GetField("DeveloperPayload")?.GetValue(receipt) as string;
                            if (string.IsNullOrEmpty(order) || !order.StartsWith(prefix, StringComparison.Ordinal)) continue;
                            purchases.Add(new AptoidePurchaseInfo
                            {
                                ProductId = type.GetField("ProductId")?.GetValue(receipt) as string,
                                PurchaseToken = type.GetField("PurchaseToken")?.GetValue(receipt) as string,
                                OrderId = order
                            });
                        }
                    }
                }
            }
            catch (Exception exception) { Report(exception); }
            args.Result?.Invoke(purchases.ToArray());
        }

        public static void Consume(EventType.AptoideBillingConsume args)
        {
            try
            {
                if (TryGetManager(false, out object manager)) Call(manager, "CompleteVerifiedPurchase", args.PurchaseToken);
            }
            catch (Exception exception) { Report(exception); }
        }

        public static void ProductListener(EventType.AptoideBillingProductListener args)
        {
            try
            {
                // 界面销毁时不创建管理器，且只移除该界面自己的委托。
                if (!TryGetManager(args.Subscribe, out object manager)) return;
                FieldInfo field = manager.GetType().GetField("ProductsChanged");
                Action listeners = field.GetValue(manager) as Action;
                listeners -= args.Changed;
                if (args.Subscribe) listeners += args.Changed;
                field.SetValue(manager, listeners);
            }
            catch (Exception exception) { Report(exception); }
        }

        private static void Report(Exception exception, Action<string> error = null)
        {
            // 不打印参数及异常全文，避免购买凭证进入日志。
            Log.Error("Aptoide event bridge failed: " + exception.GetType().Name);
            error?.Invoke("Unable to access Aptoide billing. Please update the app or try again.");
        }
    }

    public sealed class Aptoide_Initialize : AEventClass<EventType.AptoideBillingInitialize>
    {
        protected override void Run(object args) => AptoideBillingBridge.Initialize((EventType.AptoideBillingInitialize)args);
    }

    public sealed class Aptoide_Refresh : AEventClass<EventType.AptoideBillingRefresh>
    {
        protected override void Run(object args) => AptoideBillingBridge.Refresh();
    }

    public sealed class Aptoide_GetProduct : AEventClass<EventType.AptoideBillingGetProduct>
    {
        protected override void Run(object args) => AptoideBillingBridge.GetProduct((EventType.AptoideBillingGetProduct)args);
    }

    public sealed class Aptoide_Buy : AEventClass<EventType.AptoideBillingBuy>
    {
        protected override void Run(object args) => AptoideBillingBridge.Buy((EventType.AptoideBillingBuy)args);
    }

    public sealed class Aptoide_GetPending : AEventClass<EventType.AptoideBillingGetPending>
    {
        protected override void Run(object args) => AptoideBillingBridge.GetPending((EventType.AptoideBillingGetPending)args);
    }

    public sealed class Aptoide_Consume : AEventClass<EventType.AptoideBillingConsume>
    {
        protected override void Run(object args) => AptoideBillingBridge.Consume((EventType.AptoideBillingConsume)args);
    }

    public sealed class Aptoide_ProductListener : AEventClass<EventType.AptoideBillingProductListener>
    {
        protected override void Run(object args) => AptoideBillingBridge.ProductListener((EventType.AptoideBillingProductListener)args);
    }
}
