using UnityEngine;

// 金币自转：绕世界 Y 轴匀速旋转，并保持硬币竖直立起（不随根物体随机朝向倾倒）
public class CoinSpin : MonoBehaviour
{
    public float spinSpeed = 120f;

    void Start()
    {
        // 硬币模型面朝 +Z、竖直；把世界朝向重置为竖直，避免继承根物体的随机旋转
        transform.rotation = Quaternion.identity;
    }

    void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }
}
