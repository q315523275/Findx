using System;

namespace Findx.RabbitMQ.Attributes;

/// <summary>
///     RabbitMQ监听属性
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class RabbitListenerAttribute : Attribute;