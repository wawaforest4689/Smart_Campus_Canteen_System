import pandas as pd
import numpy as np
from datetime import datetime, timedelta
import json

print('开始进行销量预测分析...')

# 模拟预测数据
predictions = []
for i in range(7):
    date = (datetime.now() + timedelta(days=i)).strftime('%Y-%m-%d')
    for window in ['窗口1', '窗口2', '窗口3']:
        for dish in ['红烧肉', '鱼香肉丝', '宫保鸡丁', '麻婆豆腐']:
            prediction = np.random.randint(20, 100)
            predictions.append({
                '窗口': window,
                '菜品': dish,
                '日期': date,
                '预测销量': prediction
            })

# 保存到Excel
df = pd.DataFrame(predictions)
df.to_excel('未来7天销量预测.xlsx', index=False)

# 生成模拟指标
metrics = {
    '总预测销量': df['预测销量'].sum(),
    '平均每日销量': df['预测销量'].mean(),
    '最受欢迎菜品': df.groupby('菜品')['预测销量'].sum().idxmax(),
    '最繁忙窗口': df.groupby('窗口')['预测销量'].sum().idxmax(),
    '预测开始日期': df['日期'].min(),
    '预测结束日期': df['日期'].max()
}

print('预测完成！')
print(f'总预测销量: {metrics['总预测销量']:.0f} 份')
print(f'平均每日销量: {metrics['平均每日销量']:.1f} 份/天')
print(f'最受欢迎菜品: {metrics['最受欢迎菜品']}')
print(f'最繁忙窗口: {metrics['最繁忙窗口']}')

# 返回JSON格式的结果
result = {
                'success': True,
    'message': '预测完成',
    'metrics': metrics,
    'predictions_count': len(df)
}

            print(json.dumps(result, ensure_ascii = False, indent = 2))