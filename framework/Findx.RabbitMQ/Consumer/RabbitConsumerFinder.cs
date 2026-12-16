using System.Collections.Generic;
using System;
using Findx.RabbitMQ.Abstractions;
using Findx.RabbitMQ.Attributes;
using Findx.Reflection;

namespace Findx.RabbitMQ.Consumer;

/// <summary>
///     MQ消费者查找器
/// </summary>
public class RabbitConsumerFinder : FinderBase<Type>, IRabbitConsumerFinder
{
    protected override IEnumerable<Type> FindAllItems()
    {
        return AssemblyManager.FindTypesByAttribute<RabbitListenerAttribute>();
    }
}