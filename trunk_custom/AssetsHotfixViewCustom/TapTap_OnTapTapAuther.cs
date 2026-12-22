using System;
using UnityEngine;

namespace ET
{

    public static class UILoginComponentSystem3
    {

        //实名认证回调
        // code == 500;   // 玩家未受到限制，正常进入游戏
        // code == 1000;  // 退出防沉迷认证及检查，当开发者调用 Exit 接口时或用户认证信息无效时触发，游戏应返回到登录页
        // code == 1001;  // 用户点击切换账号，游戏应返回到登录页
        // code == 1030;  // 用户当前时间无法进行游戏，此时用户只能退出游戏或切换账号
        // code == 1050;  // 用户无可玩时长，此时用户只能退出游戏或切换账号
        // code == 1100;  // 当前用户因触发应用设置的年龄限制无法进入游戏
        // code == 1200;  // 数据请求失败，游戏需检查当前设置的应用信息是否正确及判断当前网络连接是否正常
        // code == 9002;  // 实名过程中点击了关闭实名窗，游戏可重新开始防沉迷认证
        public static  async ETTask OnAntiAddictionHandler(this UILoginComponent self, int code, string errormsg)
        {
            if (code == 1050)
            {
                FloatTipManager.Instance.ShowFloatTip("用户无可玩时长，此时用户只能退出游戏或切换账号");
                return;
            }

            if (code != 500)
            {
                FloatTipManager.Instance.ShowFloatTip("实名认证失败");
                return;
            }

            int age = 0;
            int  remaintime = 0;
#if UNITY_ANDROID
            //获取年龄
             age = TapSDKHelper.GetAgeRange();
             //获取剩余游戏时长
             remaintime = TapSDKHelper.GetRemainingTime();
#endif

            AccountInfoComponent accountInfoComponent = self.ZoneScene().GetComponent<AccountInfoComponent>();
            accountInfoComponent.Age_Type = age;

            string account = accountInfoComponent.Account;
            string password = accountInfoComponent.Password;
            string loginType = accountInfoComponent.LoginType;

            if (loginType == "3" || loginType == "4")
            {
                password = "3";
                loginType = "3";
            }

            long instanceid = self.InstanceId;

            C2A_TapTapAuther c2A_TapTapAuther = new C2A_TapTapAuther() { 
                Account = account,
                Password = password,   
                LoginType = int.Parse(loginType),
                age_type = age
            };
            Session accountSession = self.ZoneScene().GetComponent<NetKcpComponent>().Create(NetworkHelper.ToIPEndPoint(self.ServerInfo.ServerIp));
            A2C_TapTapAuther a2C_TikTokVerifyUser = (A2C_TapTapAuther)await accountSession.Call(c2A_TapTapAuther);
            accountSession.Dispose();

            if (instanceid != self.InstanceId)
            {
                FloatTipManager.Instance.ShowFloatTip("实名认证失败");
                return;
            }

            self.RequestLoginV20(account, password, loginType).Coroutine();
        }


        public static async ETTask OnAntiAddictionHandler_V20(this UILoginComponent self, int code, string errormsg)
        {
            if (code == 1050)
            {
                FloatTipManager.Instance.ShowFloatTip("用户无可玩时长，此时用户只能退出游戏或切换账号");
                return;
            }

            if (code != 500)
            {
                FloatTipManager.Instance.ShowFloatTip("实名认证失败");
                return;
            }

            int age = 0;
            int remaintime = 0;
#if UNITY_ANDROID
#if UNITY_2022_1_OR_NEWER
            age = await TapSDKV20Helper.GetAgeRange();
            remaintime = await TapSDKV20Helper.GetRemainingTime();
#endif
#endif
            AccountInfoComponent accountInfoComponent = self.ZoneScene().GetComponent<AccountInfoComponent>();
            accountInfoComponent.Age_Type = age;

            string account = accountInfoComponent.Account;
            string password = accountInfoComponent.Password;
            string loginType = accountInfoComponent.LoginType;

            if (loginType == "3" || loginType == "4")
            {
                password = "3";
                loginType = "3";
            }

            long instanceid = self.InstanceId;

            C2A_TapTapAuther c2A_TapTapAuther = new C2A_TapTapAuther()
            {
                Account = account,
                Password = password,
                LoginType = int.Parse(loginType),
                age_type = age
            };
            Session accountSession = self.ZoneScene().GetComponent<NetKcpComponent>().Create(NetworkHelper.ToIPEndPoint(self.ServerInfo.ServerIp));
            A2C_TapTapAuther a2C_TikTokVerifyUser = (A2C_TapTapAuther)await accountSession.Call(c2A_TapTapAuther);
            accountSession.Dispose();

            if (instanceid != self.InstanceId)
            {
                FloatTipManager.Instance.ShowFloatTip("实名认证失败");
                return;
            }

            self.RequestLoginV20(account, password, loginType).Coroutine();
        }
    }

    public class TapTap_OnTapTapShare : AEventClass<EventType.TapTapShare>
    {
        protected override void Run(object numerice)
        {
            EventType.TapTapShare args = numerice as EventType.TapTapShare;

            GlobalHelp.TapTapShare(args.Content);
        }
    }

    public class TapTap_OnTapTapGetOAID : AEventClass<EventType.TapTapGetOAID>
    {
        protected override void Run(object numerice)
        {
            EventType.TapTapGetOAID args = numerice as EventType.TapTapGetOAID;

            Log.ILog.Debug($"RequestGetDeviceOAID");
            GameObject.Find("Global").GetComponent<Init>().OnGetDeviceOAIDHandler = (string text) =>
            {
                UI ui = UIHelper.GetUI(args.ZoneScene, UIType.UILogin);
                ui.GetComponent<UILoginComponent>().OnGetDeviceOAID(text);
            };

            GameObject.Find("Global").GetComponent<Init>().GetDeviceOAID();
        }
    };

    /// <summary>
    /// 读取分包渠道号（HumeSDK）。照 OAID 的委托回调模式：Mono 层读出渠道号后通过
    /// OnGetHumeChannelHandler 回调热更层，存进 AccountInfoComponent。
    /// GetHumeChannel 方法只在 TikTokGuanFu8 官服包（BigVersion>=28）的 Mono 层编译，老包没有该方法，
    /// 因此必须先按 BigVersion 门槛判断、在引用新成员之前 return，老包就不会执行到对新方法的调用。
    /// </summary>
    public class TikTok_OnGetHumeChannel : AEventClass<EventType.GetHumeChannel>
    {
        protected override void Run(object numerice)
        {
            EventType.GetHumeChannel args = numerice as EventType.GetHumeChannel;

            GameObject global = GameObject.Find("Global");
            Init init = global == null ? null : global.GetComponent<Init>();
            if (init == null)
            {
                Log.ILog.Debug($"TikTok_OnGetHumeChannel: Global/Init 不存在，跳过");
                return;
            }

            // 老包（BigVersion<28）的 Mono 层没有 GetHumeChannel 方法，必须在引用它之前跳过。
            // 与 UI 入口 FenXiang_TikTok 的显示门槛（>=28）保持一致。
            if (init.BigVersion < 28)
            {
                Log.ILog.Debug($"TikTok_OnGetHumeChannel: BigVersion={init.BigVersion} < 28，跳过");
                return;
            }

            init.OnGetHumeChannelHandler = channel =>
            {
                UI ui = UIHelper.GetUI(args.ZoneScene, UIType.UILogin);
                ui?.GetComponent<UILoginComponent>()?.OnGetHumeChannel(channel);
            };
            init.GetHumeChannel();
        }
    };


    public class TapTap_OnTapTapSdkInit : AEventClass<EventType.TapTapSdkInit>
    {
        protected override void Run(object numerice)
        {
#if UNITY_ANDROID
            TapSDKHelper.Init();
#endif
        }
    }

    public class TapTap_OnTapTapSdkInit_V20 : AEventClass<EventType.TapTapSdkInit_V20>
    {
        protected override void Run(object numerice)
        {
#if UNITY_ANDROID
#if UNITY_2022_1_OR_NEWER
            TapSDKV20Helper.Init();
#endif
#endif
        }
    }

    [Event]
    public class TapTap_OnTapTapLogin : AEventClass<EventType.TapTapLogin>
    {
        protected override async void Run(object a)
        {
            EventType.TapTapLogin args = a as EventType.TapTapLogin;

            await ETTask.CompletedTask;
            Init init = GameObject.Find("Global").GetComponent<Init>();
            Log.ILog.Debug("GetTapUserInfo: init.TapTapLogin");
            string tatapid = await init.TapTapLogin();

            if (string.IsNullOrEmpty(tatapid))
            {
                FloatTipManager.Instance.ShowFloatTip("请确认是否登录TapTap！");
                return;
            }
            Log.ILog.Debug($"GetTapUserInfo1111: {tatapid}");

            UI ui = UIHelper.GetUI(args.ZoneScene, UIType.UILogin);
            UILoginComponent uILoginComponent = ui.GetComponent<UILoginComponent>();
            uILoginComponent.LoginType = args.LoginType;
            uILoginComponent.OnGetTapUserInfo(tatapid);
        }
    }

    public class TapTap_OnTapTapAuther : AEventClass<EventType.TapTapAuther>
    {
        protected override void Run(object numerice)
        {
            EventType.TapTapAuther args = numerice as EventType.TapTapAuther;

            UI ui = UIHelper.GetUI( args.ZoneScene, UIType.UILogin );

            //if (GlobalHelp.GetBigVersion() <= 23)
            //{

            //}
            //else
            //{ 

            //}
#if UNITY_ANDROID
            TapSDKHelper.AntiAddictionHandler = (int errror, string msg) =>
            {
                ui.GetComponent<UILoginComponent>().OnAntiAddictionHandler(errror, msg).Coroutine();
            };

            TapSDKHelper.RealNameAuther(args.Account);
#endif
        }

    }


    public class Google_GoogleSignIn : AEventClass<EventType.GoogleSignIn>
    {
        protected override void Run(object numerice)
        {
            EventType.GoogleSignIn args = numerice as EventType.GoogleSignIn;
            Init init = GameObject.Find("Global").GetComponent<Init>();

            init.OnGoogleSignInHandler = args.AccesstokenHandler;
            init.GooglePlayGamesSignin();
        }
    }

    public class XiaoQi_XiaoQiSignIn : AEventClass<EventType.XiaoQiSignIn>
    {
        protected override void Run(object cls)
        {
            EventType.XiaoQiSignIn args = cls as EventType.XiaoQiSignIn;
            Init init = GameObject.Find("Global").GetComponent<Init>();
            init.OnX7LoginSuccessHandler = (string token) => { args.AccesstokenHandler?.Invoke(token); };
            // 悬浮窗注销/切换小号：按文档在登出回调里清角色并回登录/选服，再拉起 SDK 登录拿新账号
            init.OnX7SwitchAccountHandler = () => { HandleX7LogoutOrSwitch(args.ZoneScene); };
            init.OnX7LogoutSuccessHandler = () => { HandleX7LogoutOrSwitch(args.ZoneScene); };
            init.OnX7LoginFailHandler = (string msg) =>
            {
                FloatTipManager.Instance.ShowFloatTip(string.IsNullOrEmpty(msg) ? "小7登录失败" : msg);
            };
            init.OnX7LoginCancelHandler = () => { };
            init.X7Login();
        }

        public static void HandleX7LogoutOrSwitch(Scene zoneScene)
        {
            long now = TimeHelper.ClientNow();
            if (now - lastSwitchHandleMs < 1000)
            {
                Log.ILog.Debug("HandleX7LogoutOrSwitch ignore duplicate");
                return;
            }
            lastSwitchHandleMs = now;

            X7LoginHelper.PendingRelogin = true;
            if (zoneScene == null || zoneScene.IsDisposed)
            {
                zoneScene = Game.GetZoneScene(1);
            }
            if (zoneScene == null)
            {
                Log.ILog.Debug("HandleX7LogoutOrSwitch: zoneScene == null");
                return;
            }

            MapComponent mapComponent = zoneScene.GetComponent<MapComponent>();
            if (mapComponent != null && mapComponent.SceneTypeEnum == (int)SceneTypeEnum.LoginScene)
            {
                UI ui = UIHelper.GetUI(zoneScene, UIType.UILogin);
                if (ui != null)
                {
                    UILoginComponent loginComponent = ui.GetComponent<UILoginComponent>();
                    loginComponent?.TryX7ReloginAfterSwitch();
                }
                return;
            }

            EventType.ReturnLogin.Instance.ZoneScene = zoneScene;
            EventType.ReturnLogin.Instance.ErrorCode = 0;
            Game.EventSystem.PublishClass(EventType.ReturnLogin.Instance);
        }

        private static long lastSwitchHandleMs;
    }

    /// <summary>
    /// 进游戏后重新挂小7切换小号回调到 Init（UIMain 只抛事件，避免热更直接碰 Init 新字段）
    /// </summary>
    public class XiaoQi_XiaoQiSwichAccount : AEventClass<EventType.XiaoQiSwichAccount>
    {
        protected override void Run(object cls)
        {
            EventType.XiaoQiSwichAccount args = cls as EventType.XiaoQiSwichAccount;
            Init init = GameObject.Find("Global").GetComponent<Init>();
            // 进游戏后仍走同一套清角色/回登录逻辑，避免只挂 UIMain 空回调导致不回登录
            init.OnX7SwitchAccountHandler = () => { XiaoQi_XiaoQiSignIn.HandleX7LogoutOrSwitch(args.ZoneScene); };
            init.OnX7LogoutSuccessHandler = () => { XiaoQi_XiaoQiSignIn.HandleX7LogoutOrSwitch(args.ZoneScene); };
        }
    }

    public class XiaoQi_XiaoQiOnPay : AEventClass<EventType.XiaoQiOnPay>
    {
        protected override void Run(object cls)
        {
            EventType.XiaoQiOnPay args = cls as EventType.XiaoQiOnPay;
            AccountInfoComponent accountInfoComponent = args.ZoneScene.GetComponent<AccountInfoComponent>();
            UserInfoComponent userInfoComponent = args.ZoneScene.GetComponent<UserInfoComponent>();
            string payJson = X7PayHelper.BuildPayJson(
                args.GameOrderId,
                args.RechargeNumber,
                accountInfoComponent.Account,
                accountInfoComponent.CurrentRoleId,
                userInfoComponent.UserInfo.Lv,
                userInfoComponent.UserInfo.Name,
                accountInfoComponent.ServerId,
                args.RechargeType);

            Log.ILog.Debug($"XiaoQiOnPay: {payJson}");
            Init init = GameObject.Find("Global").GetComponent<Init>();
            init.OnX7PaySuccessHandler = (string orderId) =>
            {
                Log.ILog.Debug($"XiaoQiOnPay success: {orderId}");
            };
            init.OnX7PayFailHandler = (string msg) =>
            {
                FloatTipManager.Instance.ShowFloatTip(string.IsNullOrEmpty(msg) ? "小7支付失败" : msg);
            };
            init.OnX7PayCancelHandler = (string orderId) =>
            {
                Log.ILog.Debug($"XiaoQiOnPay cancel: {orderId}");
            };
            GlobalHelp.X7Pay(payJson);
        }
    }

    public class XiaoQi_XiaoQiReportRole : AEventClass<EventType.XiaoQiReportRole>
    {
        protected override void Run(object cls)
        {
            EventType.XiaoQiReportRole args = cls as EventType.XiaoQiReportRole;
            string roleJson = X7PayHelper.BuildRoleReportJson(
                args.ReportType,
                args.GameGuid,
                args.RoleId,
                args.RoleLevel,
                args.RoleName,
                args.ServerId);
            Log.ILog.Debug($"XiaoQiReportRole: {roleJson}");
            GlobalHelp.X7ReportRole(roleJson);
        }
    }

    public class Login_GetSysRegionInfo : AEventClass<EventType.GetSysRegionInfo>
    {
        protected override void Run(object numerice)
        {
            EventType.GetSysRegionInfo args = numerice as EventType.GetSysRegionInfo;
            Init init = GameObject.Find("Global").GetComponent<Init>();

            AccountInfoComponent accountInfoComponent = args.ZoneScene.GetComponent<AccountInfoComponent>();
            accountInfoComponent.CurSystemLanguage = init.CurSystemLanguage;
            accountInfoComponent.CurSystemRegionCode = init.CurSystemRegionCode;
            accountInfoComponent.ByIPRegionCode = init.ByIPRegionCode;
        }
    }
}
