using BaseLib.Abstracts; // 必须引用这个，才能找到 CustomRelicPoolModel

namespace EnderLilis.Scripts.Character;

// 重点：必须继承 CustomRelicPoolModel
public class LilyRelicPool : CustomRelicPoolModel 
{
    // 暂时里面什么都不写也没关系，但这个“冒号”后缀必须有
}