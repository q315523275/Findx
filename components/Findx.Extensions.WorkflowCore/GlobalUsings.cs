//  Engine 按功能拆分目录后，组件内跨目录引用统一在此声明，避免每个文件重复堆 using。
//  仅组件内部可见，不影响对外命名空间与接口契约。
global using Findx.Extensions.WorkflowCore.Engine;
global using Findx.Extensions.WorkflowCore.Engine.Business;
global using Findx.Extensions.WorkflowCore.Engine.Model;
global using Findx.Extensions.WorkflowCore.Engine.Notify;
global using Findx.Extensions.WorkflowCore.Engine.Runtime;
global using Findx.Extensions.WorkflowCore.Engine.Sign;
